using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using StajSistemi.Domain.Entities;
using StajSistemi.Domain.Enums;
using StajSistemi.Domain.Interfaces;
using StajSistemi.Services.Ocr;

namespace StajSistemi.Services.Extractors;

// Fotoğraf ya da tarama (JPEG, PNG) biçimindeki Ek-16 belgelerini okur.
//
// Akış:
//   1) IOcrClient görseldeki kelimeleri ve konumlarını verir (Google Vision).
//   2) OcrLayout eğimi düzeltir ve konumları PDF noktasına çevirir. Sayfa fotoğrafı tam kaplamasa bile
//      sütun başlangıçlarını belgeden öğrenerek ölçeği ve kaymayı düzeltir.
//   3) FormReader, PdfFieldExtractor ile aynı satır/sütun mantığıyla alanları okur. OCR sonucu gürültülü
//      olduğundan etiketler bulanık eşleştirilir ve değerler en uygun etikete bütün olarak atanır.
//   4) ImageMarkDetector, işveren imza/kaşe alanı ile öğrenci ve danışman onay kutularını görselin piksellerinden
//      inceler (OCR imzayı göremez). Sonuç EmployerHasSignature/Stamp ve Student/AdvisorApprovalFilled bayraklarına yazılır.
public sealed class ImageFieldExtractor : IDocumentFieldExtractor
{
    private readonly IOcrClient _ocr;
    private readonly ILogger<ImageFieldExtractor> _logger;

    public ImageFieldExtractor(IOcrClient ocr, ILogger<ImageFieldExtractor> logger)
    {
        _ocr = ocr;
        _logger = logger;
    }

    public bool Supports(string fileExtension) =>
        fileExtension.Equals(".jpg", StringComparison.OrdinalIgnoreCase) ||
        fileExtension.Equals(".jpeg", StringComparison.OrdinalIgnoreCase) ||
        fileExtension.Equals(".png", StringComparison.OrdinalIgnoreCase);

    public Ek16Data Extract(string filePath) => Read(filePath).Data;

    // Alanların yanında satır konumlarını ve görüntü dönüşümünü de verir.
    internal ImageReadResult Read(string filePath)
    {
        var ocr = _ocr.Recognize(filePath);
        if (ocr.Words.Count == 0 || ocr.Width <= 0)
            throw new InvalidDataException("Görselde okunabilir metin bulunamadı.");

        var layout = OcrLayout.Build(ocr);
        var form = FormReader.Read(layout.Words)
            ?? throw new InvalidDataException("Görsel okundu ancak Ek-16 şablonu tanınamadı.");

        ReadMarks(filePath, ocr, layout, form);

        _logger.LogInformation(
            "Görsel okundu: {File}, kelime {Count}, eğim {Theta:F2} derece, ölçek {Scale:F3}, kalibrasyon {Calibrated}",
            filePath, ocr.Words.Count, layout.ThetaRadians * 180 / Math.PI, layout.Scale, layout.Calibrated);

        return new ImageReadResult(form.Data, form.YEmployer, form.YEnd, layout, ocr);
    }

    // İşveren imza/kaşe alanı ile öğrenci ve danışman onay kutularının doluluğunu görselin piksellerinden okur.
    // Hata olursa bayraklar false kalır; asıl alanların okunması bozulmaz.
    private void ReadMarks(string filePath, OcrResult ocr, PageLayout layout, FormRead form)
    {
        try
        {
            using var pixels = PixelImage.Load(filePath, ocr.Width, ocr.Height);
            if (pixels is null)
            {
                _logger.LogWarning(
                    "Görsel boyutu OCR sonucuyla uyuşmadığı için imza/onay tespiti atlandı: {File}", filePath);
                return;
            }

            var marks = ImageMarkDetector.Detect(pixels, ocr, layout, form.YEmployer, form.YEnd);
            if (marks is null)
            {
                _logger.LogWarning(
                    "\"ÖĞRENCİNİN ONAYI\" satırı bulunamadığı için imza/onay tespiti atlandı: {File}", filePath);
                return;
            }

            var m = marks.Value;
            // PDF okuyucusuyla aynı kabul: işveren kutusunda mürekkep varsa hem imza hem kaşe var sayılır.
            form.Data.EmployerHasSignature = m.EmployerMark;
            form.Data.EmployerHasStamp = m.EmployerMark;
            form.Data.StudentApprovalFilled = m.StudentFilled;
            form.Data.AdvisorApprovalFilled = m.AdvisorFilled;

            _logger.LogInformation(
                "İmza/onay tespiti: işveren alanı {Employer:F1} pt², öğrenci onayı {Student:F1} pt², danışman onayı {Advisor:F1} pt² (öğrenci -1 ise bölge bulunamadı)",
                m.EmployerArea, m.StudentArea, m.AdvisorArea);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "İmza/onay tespiti yapılamadı, bayraklar false bırakıldı: {File}", filePath);
        }
    }
}

// Bir görsel okumasının sonucu.
internal sealed record ImageReadResult(
    Ek16Data Data, double YEmployer, double YEnd, PageLayout Layout, OcrResult Ocr);

// PDF noktası cinsinden bir kelime: X sol kenar, Top üst kenar (sayfanın üstünden aşağı).
internal sealed record LayoutWord(string Text, double X, double Top);

// Eğimi düzeltilmiş ve PDF noktasına çevrilmiş sayfa.
// Piksel -> nokta dönüşümü: X = 82 + (xPiksel - OffsetX) * Scale, Top = yPiksel * Scale
internal sealed record PageLayout(
    IReadOnlyList<LayoutWord> Words, double ThetaRadians, double Scale, double OffsetX, bool Calibrated);

internal sealed record FormRow(double Top, List<LayoutWord> Words);

internal sealed record FormRead(Ek16Data Data, double YEmployer, double YEnd);

// Metin ve satır yardımcıları (OcrLayout ve FormReader ortak kullanır).
internal static class FormText
{
    public const double RowTol = 4;

    public static string Normalize(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return "";
        var sb = new StringBuilder();
        foreach (var ch in text.Replace('ı', 'I').Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark) continue;
            if (char.IsLetterOrDigit(ch)) sb.Append(char.ToUpperInvariant(ch));
        }
        return sb.ToString();
    }

    // İki yazı arasındaki düzenleme uzaklığı (kaç harf eklenip silinip değiştirilmeli).
    public static int Lev(string a, string b)
    {
        var prev = new int[b.Length + 1];
        var cur = new int[b.Length + 1];
        for (var j = 0; j <= b.Length; j++) prev[j] = j;
        for (var i = 1; i <= a.Length; i++)
        {
            cur[0] = i;
            for (var j = 1; j <= b.Length; j++)
            {
                var cost = a[i - 1] == b[j - 1] ? 0 : 1;
                cur[j] = Math.Min(Math.Min(prev[j] + 1, cur[j - 1] + 1), prev[j - 1] + cost);
            }
            (prev, cur) = (cur, prev);
        }
        return prev[b.Length];
    }

    // Satır anahtarının başı, etiket anahtarına ne kadar benziyor? 0 (hiç) ile 1 (aynı) arasında.
    public static double Sim(string rowKey, string key)
    {
        var best = 0.0;
        for (var len = Math.Max(1, key.Length - 2); len <= key.Length + 2; len++)
        {
            if (len > rowKey.Length) break;
            var d = Lev(rowKey[..len], key);
            best = Math.Max(best, 1.0 - (double)d / key.Length);
        }
        return best;
    }

    // Kelimeleri üstten alta sıralayıp aynı satıra düşenleri (RowTol içinde) gruplar.
    public static List<FormRow> ToRows(IEnumerable<LayoutWord> words, double tol = RowTol)
    {
        var rows = new List<(double Top, List<LayoutWord> Words)>();
        foreach (var w in words.OrderBy(w => w.Top))
        {
            if (rows.Count > 0 && Math.Abs(rows[^1].Top - w.Top) <= tol)
                rows[^1].Words.Add(w);
            else
                rows.Add((w.Top, new List<LayoutWord> { w }));
        }
        return rows.Select(r => new FormRow(r.Top, r.Words.OrderBy(w => w.X).ToList())).ToList();
    }

    public static string RowKey(FormRow row) =>
        Normalize(string.Concat(row.Words.Select(w => w.Text)));

    // Anahtara bulanık olarak benzeyen ilk satırın konumunu verir ("after" değerinden sonrasında).
    public static double? FindRowFuzzy(List<FormRow> rows, string key, double after = double.MinValue, double minSim = 0.7)
    {
        foreach (var r in rows)
            if (r.Top > after && Sim(RowKey(r), key) >= minSim) return r.Top;
        return null;
    }

    public static double Median(IList<double> values)
    {
        var sorted = values.OrderBy(v => v).ToList();
        var mid = sorted.Count / 2;
        return sorted.Count % 2 == 1 ? sorted[mid] : (sorted[mid - 1] + sorted[mid]) / 2;
    }
}

// OCR sonucunu PDF noktası cinsinden düz bir sayfaya çevirir: eğim düzeltme + ölçek/kayma kalibrasyonu.
internal static class OcrLayout
{
    private const double PageWidthPt = 595.304;   // A4 genişliği

    // Şablondaki sütunların sol kenarları (PDF noktası): sol etiket, sol değer, sağ etiket, sağ değer.
    private const double TplLabelL = 82, TplValueL = 208, TplLabelR = 287, TplValueR = 436;

    private sealed record PxWord(string Text, double Left, double Right, double Top);

    public static PageLayout Build(OcrResult ocr)
    {
        var theta = EstimateSkew(ocr.Words);
        var px = Deskew(ocr, theta);
        var s0 = PageWidthPt / ocr.Width;   // sayfa görüntüyü tam kaplıyorsa doğru ölçek

        // Ölçek ve kayma, belgedeki sütun başlangıçlarından öğrenilir. Bulunamazsa s0 kullanılır.
        var k = s0;
        var x0 = 0.0;
        var calibrated = false;

        var first = px.Select(p => new LayoutWord(p.Text, p.Left * s0, p.Top * s0));
        var rows = FormText.ToRows(first);
        var yStudent = FormText.FindRowFuzzy(rows, "TCKIMLIKNO");
        var yEmployer = FormText.FindRowFuzzy(rows, "ISVERENVEYAYETKILININ");
        if (yStudent is not null && yEmployer is not null)
        {
            var starts = ColumnStarts(px, s0, (yStudent.Value - 8) / s0, (yEmployer.Value - 5) / s0);
            var fit = FitColumns(starts, s0);
            if (fit is not null)
            {
                x0 = fit.Value.X0;
                k = fit.Value.K;
                calibrated = true;
            }
        }

        var words = px
            .Select(p => calibrated
                ? new LayoutWord(p.Text, TplLabelL + (p.Left - x0) * k, p.Top * k)
                : new LayoutWord(p.Text, p.Left * s0, p.Top * s0))
            .ToList();

        return new PageLayout(words, theta, k, x0, calibrated);
    }

    // Metin satırlarının eğimi: kelimelerin üst kenar açılarının (sol-üst -> sağ-üst) medyanı.
    private static double EstimateSkew(IReadOnlyList<OcrWord> words)
    {
        var angles = new List<double>();
        foreach (var w in words)
        {
            if (w.Text.Length < 3 || w.Vertices.Count < 2) continue;
            angles.Add(Math.Atan2(w.Vertices[1].Y - w.Vertices[0].Y, w.Vertices[1].X - w.Vertices[0].X));
        }
        return angles.Count == 0 ? 0.0 : FormText.Median(angles);
    }

    // Noktaları görüntü merkezi etrafında -theta kadar döndürüp satırları yatay hale getirir.
    private static List<PxWord> Deskew(OcrResult ocr, double theta)
    {
        var c = Math.Cos(theta);
        var s = Math.Sin(theta);
        var cx = ocr.Width / 2.0;
        var cy = ocr.Height / 2.0;

        var result = new List<PxWord>();
        foreach (var w in ocr.Words)
        {
            var xs = new List<double>();
            var ys = new List<double>();
            foreach (var v in w.Vertices)
            {
                var dx = v.X - cx;
                var dy = v.Y - cy;
                xs.Add(dx * c + dy * s + cx);
                ys.Add(-dx * s + dy * c + cy);
            }
            result.Add(new PxWord(w.Text, xs.Min(), xs.Max(), ys.Min()));
        }
        return result;
    }

    // Tablo bölgesindeki her satırın parça başlangıçlarını toplar: büyük bir boşluktan sonra gelen
    // ilk kelimenin sol kenarı (etiket sütunu, değer sütunu gibi).
    private static List<double> ColumnStarts(List<PxWord> words, double s0, double y0, double y1)
    {
        var tol = FormText.RowTol / s0;
        var gap = 12.0 / s0;

        var rows = new List<(double Top, List<PxWord> Words)>();
        foreach (var w in words.Where(w => w.Top >= y0 && w.Top < y1).OrderBy(w => w.Top))
        {
            if (rows.Count > 0 && Math.Abs(rows[^1].Top - w.Top) <= tol)
                rows[^1].Words.Add(w);
            else
                rows.Add((w.Top, new List<PxWord> { w }));
        }

        var starts = new List<double>();
        foreach (var row in rows)
        {
            double? prevRight = null;
            foreach (var w in row.Words.OrderBy(w => w.Left))
            {
                if (prevRight is null || w.Left - prevRight.Value > gap)
                    starts.Add(w.Left);
                prevRight = Math.Max(prevRight ?? double.MinValue, w.Right);
            }
        }
        return starts;
    }

    private static List<(double Center, int Count)> Cluster(List<double> values, double tol)
    {
        var groups = new List<List<double>>();
        foreach (var v in values.OrderBy(v => v))
        {
            if (groups.Count > 0 && v - groups[^1][^1] <= tol)
                groups[^1].Add(v);
            else
                groups.Add(new List<double> { v });
        }
        return groups.Select(g => (FormText.Median(g), g.Count)).ToList();
    }

    // Sütun başlangıçlarından en iyi (x0, k) çiftini bulur: sol etiket sütunu x0'a, sağ değer sütunu da
    // şablondaki oranına denk gelmeli ve aradaki iki sütun da yerinde olmalıdır.
    private static (double X0, double K)? FitColumns(List<double> starts, double s0)
    {
        var candidates = Cluster(starts, 8.0 / s0).Where(c => c.Count >= 3).ToList();

        (double Score, double X0, double K)? best = null;
        foreach (var a in candidates)
        {
            foreach (var b in candidates)
            {
                if (b.Center <= a.Center) continue;

                var k = (TplValueR - TplLabelL) / (b.Center - a.Center);   // nokta / piksel
                if (k / s0 < 0.7 || k / s0 > 1.4) continue;

                var tol = 7.0 / k;
                var predictedValueL = a.Center + (TplValueL - TplLabelL) / k;
                var predictedLabelR = a.Center + (TplLabelR - TplLabelL) / k;
                var weightValueL = candidates.Where(c => Math.Abs(c.Center - predictedValueL) <= tol).Sum(c => c.Count);
                var weightLabelR = candidates.Where(c => Math.Abs(c.Center - predictedLabelR) <= tol).Sum(c => c.Count);
                if (weightValueL == 0 || weightLabelR == 0) continue;

                var score = a.Count + b.Count + weightValueL + weightLabelR - 20 * Math.Abs(Math.Log(k / s0));
                if (best is null || score > best.Value.Score)
                    best = (score, a.Center, k);
            }
        }
        return best is null ? null : (best.Value.X0, best.Value.K);
    }
}

// PDF noktası cinsinden düz sayfadan Ek-16 alanlarını okur.
internal static class FormReader
{
    // Sütun başlangıçları (PDF noktası): etiket bölgeleri ile değer bölgelerini ayıran eşikler.
    private const double LeftValueX = 170;     // sol değer sütunu (el yazısı, yazdırılmış değerden birkaç punto sola başlayabilir)
    private const double RightLabelX = 280;    // sağ etiket sütunu (şablondaki yeri; bölümün gerçek sütunu FindRightLabelX ile bulunur)
    private const double RightValueX = 415;    // sağ değer sütunu
    private const double RightLabelSearchX = 270;  // sağ etiket sütununu arama aralığının başı
    private const double RightLabelShift = 30;     // sütun şablondakinden bu kadar sağdaysa sınır kaydırılır
    private const double RightLabelMargin = 8;     // kaydırılan sınırın etiketlerden payı
    private const double LeftOnlyMaxX = 310;   // işveren bölümünde "İmza / Kaşe" yazısını alma

    // Değer satırlarını etiketlere atarken kullanılan ayarlar.
    private const double EmptyCost = 13;       // değeri olmayan (boş) etiketin maliyeti
    private const double BoundaryWeight = 10;  // birbirine yakın iki satırı farklı etiketlere bölmenin cezası
    private const double LineGap = 18;         // bundan yakın satırlar çoğunlukla aynı hücrenin devamıdır
    private const double LabelMinSim = 0.6;    // etiket eşleştirmede en düşük benzerlik

    private sealed record Field(char Col, string Key, string Name);
    private sealed record Label(string Name, double Top);

    private static readonly Field[] StudentFields =
    {
        new('L', "TCKIMLIKNO", "tc"),
        new('L', "ADISOYADI", "ad"),
        new('L', "DOGUMTARIHI", "dogum"),
        new('L', "OGRENCINUMARASI", "no"),
        new('L', "IKAMETGAH", "adres"),
        new('R', "BOLUMU", "bolum"),
        new('R', "DAHAONCE", "onceki"),
        new('R', "OGRETIMYILI", "yil"),
        new('R', "EPOSTAADRESI", "iletisim"),
        new('R', "SAGLIKYARDIM", "saglik"),
    };

    private static readonly Field[] CompanyFields =
    {
        new('L', "ADI", "ad"),
        new('L', "HIZMETALANI", "hizmet"),
        new('L', "TELEFONNO", "tel"),
        new('L', "FAKSNO", "faks"),
        new('L', "EPOSTAADRESI", "eposta"),
        new('L', "WEBADRESI", "web"),
        new('L', "MUHENDISSAYISI", "muh"),
        new('L', "ADRESBILGISI", "adres"),
        new('R', "YURTDISI", "yurtdisi"),
        new('R', "STAJBASLAMA", "bas"),
        new('R', "STAJBITIS", "bit"),
        new('R', "STAJGUNSAYISI", "gun"),
        new('R', "HAFTASONU", "hs"),
        new('R', "CALISANSAYISI", "calisan"),
        new('R', "UCRETALIYOR", "ucret"),
    };

    private static readonly Field[] EmployerFields =
    {
        new('L', "ADISOYADI", "ad"),
        new('L', "GOREVUNVANI", "unvan"),
        new('L', "EPOSTAADRESI", "eposta"),
        new('L', "TELEFONNO", "tel"),
    };

    private static readonly string[] DateFormats =
        { "dd.MM.yyyy", "d.M.yyyy", "dd/MM/yyyy", "d/M/yyyy", "yyyy-MM-dd" };

    // "05xx" ya da "+90 5xx" ile başlayan telefon örüntüsü ("/" işaretine güvenilmez).
    private static readonly Regex PhonePattern =
        new(@"(\+\s?90|\b0)\s?\(?[2-5]\d{2}\)?\s?\d{3}\s?\d{2}\s?\d{2}");

    public static FormRead? Read(IReadOnlyList<LayoutWord> words)
    {
        var all = words.ToList();
        var rows = FormText.ToRows(all);

        var yStudent = FormText.FindRowFuzzy(rows, "TCKIMLIKNO");
        var yCompany = FormText.FindRowFuzzy(rows, "STAJYAPILANYERIN");
        var yEmployer = FormText.FindRowFuzzy(rows, "ISVERENVEYAYETKILININ");
        if (yStudent is null || yCompany is null || yEmployer is null)
            return null;
        var yEnd = FormText.FindRowFuzzy(rows, "OGRENCININONAYI", after: yEmployer.Value) ?? double.MaxValue;

        var s = ReadSection(all, yStudent.Value - 8, yCompany.Value - 5, StudentFields);
        var c = ReadSection(all, yCompany.Value + 3, yEmployer.Value - 5, CompanyFields, wideField: "adres");
        var e = ReadSection(all, yEmployer.Value + 3, yEnd - 5, EmployerFields, leftOnly: true);

        var data = new Ek16Data
        {
            StudentFullName = Get(s, "ad"),
            BirthDate = ParseDate(Get(s, "dogum")),
            StudentNo = Get(s, "no"),
            Address = Get(s, "adres"),
            Department = Get(s, "bolum"),
            PreviousInternshipDays = ParseInt(Get(s, "onceki")),
            AcademicYear = Get(s, "yil"),

            CompanyName = Get(c, "ad"),
            ServiceArea = Get(c, "hizmet"),
            CompanyPhone = CleanPhone(Get(c, "tel")),
            CompanyFax = Get(c, "faks"),
            CompanyEmail = Get(c, "eposta", noSpaces: true),
            CompanyWeb = Get(c, "web", noSpaces: true),
            EngineerCount = ParseInt(Get(c, "muh")),
            CompanyAddress = Get(c, "adres"),
            StartDate = ParseDate(Get(c, "bas")),
            EndDate = ParseDate(Get(c, "bit")),
            InternshipDays = ParseInt(Get(c, "gun")),
            EmployeeCount = ParseInt(Get(c, "calisan")),
            IsAbroad = ParseBool(Get(c, "yurtdisi")),
            WorksOnWeekends = ParseBool(Get(c, "hs")),
            IsPaid = ParseBool(Get(c, "ucret")),

            EmployerFullName = Get(e, "ad"),
            EmployerTitle = Get(e, "unvan"),
            EmployerEmail = Get(e, "eposta", noSpaces: true),
            EmployerPhone = CleanPhone(Get(e, "tel")),
        };

        ReadIdentity(Get(s, "tc"), data);
        ReadContact(Get(s, "iletisim"), data);

        var health = Regex.Match(Get(s, "saglik") ?? "", @"([1-6])\s*-\s*[☒☑✔✓xX]");
        if (health.Success) data.HealthAidStatus = int.Parse(health.Groups[1].Value);

        if (string.IsNullOrWhiteSpace(data.StudentFullName) &&
            string.IsNullOrWhiteSpace(data.TcNo) &&
            string.IsNullOrWhiteSpace(data.StudentNo))
            throw new InvalidDataException("Görsel okundu ancak doldurulmuş Ek-16 öğrenci alanları bulunamadı.");

        return new FormRead(data, yEmployer.Value, yEnd);
    }

    // "T.C. Kimlik No / Uyruğu" hücresi: 11 haneli numara ve ardından uyruk ("/ T.C.").
    private static void ReadIdentity(string? text, Ek16Data data)
    {
        var compact = (text ?? "").Replace(" ", "");

        // 11 haneli numara bulunamazsa uzun rakam dizisi alınır; böylece hata "numara okunamadı" yerine
        // "numara 11 haneli değil" olarak raporlanır.
        var number = Regex.Match(compact, @"\d{11}");
        if (!number.Success) number = Regex.Match(compact, @"\d{6,}");
        if (!number.Success) return;

        data.TcNo = number.Value;

        var rest = FormText.Normalize(compact[(number.Index + number.Length)..]);
        if (rest.Contains("TC") || rest.Contains("TURK"))
            data.Nationality = Nationality.TC;
        else if (rest.Contains("YAB"))
            data.Nationality = Nationality.Yabanci;
    }

    // "E-posta / Telefon" hücresi: e-posta (satır sonunda bölünmüş olabilir) ve telefon.
    private static void ReadContact(string? text, Ek16Data data)
    {
        var contact = text ?? "";
        var phone = PhonePattern.Match(contact);

        var email = (phone.Success ? contact[..phone.Index] : contact).Replace("/", "").Replace(" ", "");
        if (email.Length > 0) data.StudentEmail = email;
        if (phone.Success) data.StudentPhone = CleanPhone(phone.Value.Trim());
    }

    // ---- Bölüm okuma ----

    private static Dictionary<string, List<string>> ReadSection(
        List<LayoutWord> all, double y0, double y1, Field[] fields,
        string? wideField = null, bool leftOnly = false)
    {
        var sec = all.Where(w => w.Top >= y0 && w.Top < y1).ToList();
        var result = fields.ToDictionary(f => f.Name, _ => new List<string>());
        var rightLabelX = FindRightLabelX(sec);

        // 1) Etiketleri bul: her sütunda şablondaki sırayı bozmayan en iyi eşleşme.
        var left = new List<Label>();
        var right = new List<Label>();
        foreach (var (col, lo, hi) in new[] { ('L', 0.0, LeftValueX), ('R', rightLabelX, RightValueX) })
        {
            var colFields = fields.Where(f => f.Col == col).ToArray();
            if (colFields.Length == 0) continue;

            var rows = FormText.ToRows(sec.Where(w => w.X >= lo && w.X < hi));
            (col == 'L' ? left : right).AddRange(MatchLabels(rows, colFields));
        }
        var labels = InferMissing(fields, left, right);

        double? wideTop = null;
        if (wideField != null)
        {
            var wide = labels['L'].FirstOrDefault(l => l.Name == wideField);
            if (wide != null) wideTop = wide.Top - 6;
        }

        // 2) Değer satırlarını etiketlere ata.
        foreach (var (col, lo) in new[] { ('L', LeftValueX), ('R', RightValueX) })
        {
            var mine = labels[col];
            if (mine.Count == 0) continue;

            var valueWords = sec.Where(w => w.X >= lo && IsValueWord(w, col, wideTop, leftOnly, rightLabelX)).ToList();
            var lines = FormText.ToRows(valueWords)
                .Select(r => (r.Top, Text: string.Join(" ", r.Words.Select(x => x.Text))))
                .ToList();

            foreach (var (name, parts) in AssignLines(mine, MergeSlashLines(lines)))
                result[name].AddRange(parts);
        }
        return result;
    }

    // Bölümdeki sağ etiket sütununun gerçek başlangıcına göre sol değer sütununun sağ sınırını verir.
    // Resmi formda "Staj Yapılan Yerin" tablosunun sütunları öğrenci tablosundan farklı yerde başlar
    // ve el yazısı sabit sınırın dışına taşabilir; sabit 280 kullanılırsa "A.S." ya da telefonun son
    // hanesi değer sayılmaz. 270 ile RightValueX arasında en az 4 kelimenin hizalandığı ilk yer etiket
    // sütunudur. Şablondaki yerinden belirgin biçimde sağdaysa sınır oraya göre kaydırılır; değilse
    // (öğrenci tablosu, düzgün hizalı formlar) eski sabit sınır kullanılır.
    private static double FindRightLabelX(List<LayoutWord> sec)
    {
        var xs = sec.Where(w => w.X >= RightLabelSearchX && w.X < RightValueX).Select(w => w.X).OrderBy(x => x);

        var groups = new List<List<double>>();
        foreach (var x in xs)
        {
            if (groups.Count > 0 && x - groups[^1][^1] <= 6) groups[^1].Add(x);
            else groups.Add(new List<double> { x });
        }

        var column = groups.FirstOrDefault(g => g.Count >= 4);
        if (column is null) return RightLabelX;

        var start = FormText.Median(column);
        return start >= RightLabelX + RightLabelShift ? start - RightLabelMargin : RightLabelX;
    }

    private static bool IsValueWord(LayoutWord w, char col, double? wideTop, bool leftOnly, double rightLabelX)
    {
        if (col == 'R') return wideTop is null || w.Top < wideTop;                 // geniş adres satırının taşmasını alma
        if (leftOnly) return w.X < LeftOnlyMaxX;
        return w.X < rightLabelX || (wideTop is not null && w.Top >= wideTop);     // geniş alan iki sütunu da kaplar
    }

    // Etiket satırlarını şablondaki etiketlerle eşleştirir. Sıra bozulmaz; toplam benzerlik en büyüktür.
    // Benzerliği düşük etiketler eşleşmeden kalır (sonra InferMissing tahmin eder).
    private static List<Label> MatchLabels(List<FormRow> rows, Field[] fields)
    {
        var n = fields.Length;
        var m = rows.Count;
        var keys = rows.Select(FormText.RowKey).ToList();

        var sim = new double[n, m];
        for (var i = 0; i < n; i++)
            for (var j = 0; j < m; j++)
                sim[i, j] = FormText.Sim(keys[j], fields[i].Key);

        // dp[i, j]: ilk i etiket ve ilk j satırla ulaşılan en iyi toplam benzerlik.
        var dp = new double[n + 1, m + 1];
        var kind = new int[n + 1, m + 1];    // 0: etiket eşleşmedi, 1: satır atlandı, 2: eşleşti
        var prevJ = new int[n + 1, m + 1];
        for (var i = 1; i <= n; i++)
        {
            for (var j = 0; j <= m; j++)
            {
                var best = dp[i - 1, j];
                var k = 0;
                var pj = j;
                if (j > 0)
                {
                    if (dp[i, j - 1] > best) { best = dp[i, j - 1]; k = 1; pj = j - 1; }
                    var s = sim[i - 1, j - 1];
                    if (s >= LabelMinSim && dp[i - 1, j - 1] + s > best) { best = dp[i - 1, j - 1] + s; k = 2; pj = j - 1; }
                }
                dp[i, j] = best;
                kind[i, j] = k;
                prevJ[i, j] = pj;
            }
        }

        var result = new List<Label>();
        var ii = n;
        var jj = m;
        while (ii > 0)
        {
            var k = kind[ii, jj];
            var pj = prevJ[ii, jj];
            if (k == 2) { result.Add(new Label(fields[ii - 1].Name, rows[pj].Top)); ii--; jj = pj; }
            else if (k == 1) jj = pj;
            else ii--;
        }
        return result.OrderBy(l => l.Top).ToList();
    }

    // Eşleşmeyen etiketlerin konumunu tahmin eder.
    // 1) Tablo iki sütunlu: aynı sıradaki sol ve sağ etiketler aynı yükseklikte, farkları eşleşen çiftlerden öğrenilir.
    // 2) Hâlâ eksik olup iki komşusu bulunan etiket, komşularının ortasına konur.
    private static Dictionary<char, List<Label>> InferMissing(Field[] fields, List<Label> left, List<Label> right)
    {
        var names = new Dictionary<char, List<string>>
        {
            ['L'] = fields.Where(f => f.Col == 'L').Select(f => f.Name).ToList(),
            ['R'] = fields.Where(f => f.Col == 'R').Select(f => f.Name).ToList(),
        };
        var pos = new Dictionary<char, Dictionary<string, double>>
        {
            ['L'] = left.ToDictionary(l => l.Name, l => l.Top),
            ['R'] = right.ToDictionary(l => l.Name, l => l.Top),
        };

        var pairs = names['L'].Zip(names['R']).ToList();
        var diffs = pairs
            .Where(p => pos['L'].ContainsKey(p.First) && pos['R'].ContainsKey(p.Second))
            .Select(p => pos['R'][p.Second] - pos['L'][p.First])
            .ToList();
        if (diffs.Count > 0)
        {
            var offset = FormText.Median(diffs);
            foreach (var (l, r) in pairs)
            {
                if (pos['L'].ContainsKey(l) && !pos['R'].ContainsKey(r))
                    pos['R'][r] = pos['L'][l] + offset;
                else if (pos['R'].ContainsKey(r) && !pos['L'].ContainsKey(l))
                    pos['L'][l] = pos['R'][r] - offset;
            }
        }

        foreach (var col in new[] { 'L', 'R' })
        {
            var order = names[col];
            for (var i = 0; i < order.Count; i++)
            {
                if (pos[col].ContainsKey(order[i])) continue;

                double? prev = null;
                for (var p = i - 1; p >= 0; p--)
                    if (pos[col].TryGetValue(order[p], out var pv)) { prev = pv; break; }

                double? next = null;
                for (var q = i + 1; q < order.Count; q++)
                    if (pos[col].TryGetValue(order[q], out var nv)) { next = nv; break; }

                if (prev is not null && next is not null)
                    pos[col][order[i]] = (prev.Value + next.Value) / 2;
            }
        }

        return new Dictionary<char, List<Label>>
        {
            ['L'] = pos['L'].Select(kv => new Label(kv.Key, kv.Value)).OrderBy(l => l.Top).ToList(),
            ['R'] = pos['R'].Select(kv => new Label(kv.Key, kv.Value)).OrderBy(l => l.Top).ToList(),
        };
    }

    // Kimlik hücresinde "28473910206" satırının devamı olan "/ T.C." satırını önceki satıra ekler.
    private static List<(double Top, string Text)> MergeSlashLines(List<(double Top, string Text)> lines)
    {
        var merged = new List<(double Top, string Text)>();
        foreach (var line in lines)
        {
            if (merged.Count > 0 && line.Text.TrimStart().StartsWith('/'))
                merged[^1] = (merged[^1].Top, merged[^1].Text + " " + line.Text);
            else
                merged.Add(line);
        }
        return merged;
    }

    // Değer satırlarını etiketlere atar. Satırlar üstten alta, etiketler de üstten alta sıralıdır; her etikete
    // bitişik bir satır grubu düşer (boş da olabilir). Maliyet: etiketin konumu ile grubun ilk satırı ya da
    // ortası arasındaki fark (hangisi küçükse). Çok satırlı hücrede etiket tepede ya da ortada durabilir.
    private static Dictionary<string, List<string>> AssignLines(List<Label> labels, List<(double Top, string Text)> lines)
    {
        var n = labels.Count;
        var m = lines.Count;

        double Boundary(int a)
        {
            if (a <= 0 || a >= m) return 0;
            return BoundaryWeight * Math.Max(0, 1 - (lines[a].Top - lines[a - 1].Top) / LineGap);
        }

        double Cost(int i, int a, int b)
        {
            if (a == b) return EmptyCost;
            var first = lines[a].Top;
            var last = lines[b - 1].Top;
            var center = (first + last) / 2;
            var t = labels[i].Top;
            // Sağlık yardımı gibi başlık etiketlerinde değerler etiketin bir satır altından başlar.
            var expectedFirst = t + (labels[i].Name == "saglik" ? 12.0 : 0.0);
            return Math.Min(Math.Abs(first - expectedFirst), Math.Abs(t - center)) + Boundary(a);
        }

        const double Inf = double.MaxValue / 4;
        var dp = new double[n + 1, m + 1];
        var back = new int[n + 1, m + 1];
        for (var i = 0; i <= n; i++)
            for (var j = 0; j <= m; j++)
                dp[i, j] = Inf;
        dp[0, 0] = 0;

        for (var i = 1; i <= n; i++)
        {
            for (var j = 0; j <= m; j++)
            {
                for (var a = 0; a <= j; a++)
                {
                    if (dp[i - 1, a] >= Inf) continue;
                    var cost = dp[i - 1, a] + Cost(i - 1, a, j);
                    if (cost < dp[i, j])
                    {
                        dp[i, j] = cost;
                        back[i, j] = a;
                    }
                }
            }
        }

        var result = labels.ToDictionary(l => l.Name, _ => new List<string>());
        var end = m;
        for (var i = n; i >= 1; i--)
        {
            var start = back[i, end];
            for (var k = start; k < end; k++)
                result[labels[i - 1].Name].Add(lines[k].Text);
            end = start;
        }
        return result;
    }

    // ---- Değer çözümleme ----

    private static string? Get(Dictionary<string, List<string>> section, string name, bool noSpaces = false)
    {
        if (!section.TryGetValue(name, out var parts) || parts.Count == 0) return null;
        var text = string.Join(noSpaces ? "" : " ", parts).Trim();
        if (noSpaces) text = text.Replace(" ", "");
        return text.Length == 0 ? null : text;
    }

    // OCR "+ 90 532 111 22 33" gibi aralıklar üretebilir: 12 haneli +90 numaraları standart biçime getirilir.
    private static string? CleanPhone(string? phone)
    {
        if (string.IsNullOrWhiteSpace(phone)) return null;

        var digits = new string(phone.Where(char.IsDigit).ToArray());
        if (digits.Length == 12 && digits.StartsWith("90"))
            return $"+90 {digits[2..5]} {digits[5..8]} {digits[8..10]} {digits[10..12]}";

        return Regex.Replace(phone.Trim(), @"^\+\s+", "+");
    }

    private static int? ParseInt(string? value) =>
        int.TryParse(value?.Trim(), out var n) ? n : null;

    // OCR tarihin içine boşluk koyabilir ("01 .07.2026"); boşluklar silinir.
    private static DateTime? ParseDate(string? value) =>
        DateTime.TryParseExact(value?.Replace(" ", "").Trim(), DateFormats,
            CultureInfo.GetCultureInfo("tr-TR"), DateTimeStyles.None, out var date) ? date : null;

    private static bool? ParseBool(string? value) => FormText.Normalize(value) switch
    {
        "E" or "EVET" => true,
        "H" or "HAYIR" => false,
        _ => null
    };
}
