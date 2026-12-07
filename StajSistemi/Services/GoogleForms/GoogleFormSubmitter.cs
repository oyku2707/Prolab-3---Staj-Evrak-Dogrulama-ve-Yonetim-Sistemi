using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using StajSistemi.Domain.Entities;
using StajSistemi.Domain.Enums;

namespace StajSistemi.Services.GoogleForms;

public class GoogleFormSubmitResult
{
    public bool Success { get; init; }
    public string? Error { get; init; }
    public int Answered { get; init; }
    public List<string> Unmapped { get; init; } = new();
}

public interface IGoogleFormSubmitter
{
    Task<GoogleFormSubmitResult> SubmitAsync(string formUrl, Ek16Data data);
}

// Herkese açık bir Google Form'un sorularını sayfadan okur, başlıklara göre Ek-16 alanlarıyla
// eşleştirir ve cevapları formResponse adresine gönderir. Tek sayfalı, giriş gerektirmeyen formlar için.
public class GoogleFormSubmitter : IGoogleFormSubmitter
{
    private record Question(string Title, long EntryId, int Type, List<string> Options);

    // Sıra önemli: özel olanlar (işveren, firma) genel olanlardan (ad soyad, adres, telefon) önce gelir.
    private record FieldDef(string[] Keywords, Func<Ek16Data, object?> Get);

    private static readonly FieldDef[] Fields =
    {
        new(new[] { "isverenadi", "yetkiliadi", "isverenadsoyad", "yetkiliadsoyad", "isverenisim" }, d => d.EmployerFullName),
        new(new[] { "isverenunvan", "yetkiliunvan", "unvan" }, d => d.EmployerTitle),
        new(new[] { "isverentelefon", "yetkilitelefon" }, d => d.EmployerPhone),
        new(new[] { "isvereneposta", "yetkilieposta" }, d => d.EmployerEmail),
        new(new[] { "firmatelefon", "isletmetelefon", "kurumtelefon", "sirkettelefon" }, d => d.CompanyPhone),
        new(new[] { "firmaeposta", "isletmeeposta", "kurumeposta", "sirketeposta" }, d => d.CompanyEmail),
        new(new[] { "firmaadres", "isletmeadres", "kurumadres", "sirketadres", "isyeriadres" }, d => d.CompanyAddress),
        new(new[] { "firmaadi", "isletmeadi", "kurumadi", "sirketadi", "isyeriadi", "stajyapilan" }, d => d.CompanyName),
        new(new[] { "stajbaslangic", "baslangictarihi", "stajbaslama" }, d => d.StartDate),
        new(new[] { "stajbitis", "bitistarihi" }, d => d.EndDate),
        new(new[] { "stajgunsayisi", "stajgunu", "gunsayisi", "toplamstajgun" }, d => d.InternshipDays),
        new(new[] { "oncekistaj", "dahaoncekistaj" }, d => d.PreviousInternshipDays),
        new(new[] { "yurtdisi" }, d => d.IsAbroad),
        new(new[] { "haftasonu" }, d => d.WorksOnWeekends),
        new(new[] { "ucret" }, d => d.IsPaid),
        new(new[] { "muhendissayisi" }, d => d.EngineerCount),
        new(new[] { "calisansayisi", "personelsayisi" }, d => d.EmployeeCount),
        new(new[] { "tckimlik", "kimlikno", "tcno", "kimliknumarasi", "tcnumarasi", "tckn" }, d => d.TcNo),
        new(new[] { "uyruk" }, d => d.Nationality),
        new(new[] { "ogrencino", "ogrencinumarasi" }, d => d.StudentNo),
        new(new[] { "dogumtarihi" }, d => d.BirthDate),
        new(new[] { "bolum" }, d => d.Department),
        new(new[] { "saglik" }, d => d.HealthAidStatus),
        new(new[] { "eposta", "email", "mail" }, d => d.StudentEmail),
        new(new[] { "telefon", "ceptel", "gsm" }, d => d.StudentPhone),
        new(new[] { "adres", "ikametgah" }, d => d.Address),
        new(new[] { "adsoyad", "adisoyadi", "isimsoyisim", "ogrenciadi", "adiniz" }, d => d.StudentFullName),
    };

    private readonly IHttpClientFactory _httpFactory;

    public GoogleFormSubmitter(IHttpClientFactory httpFactory)
    {
        _httpFactory = httpFactory;
    }

    public async Task<GoogleFormSubmitResult> SubmitAsync(string formUrl, Ek16Data data)
    {
        var client = _httpFactory.CreateClient();
        client.Timeout = TimeSpan.FromSeconds(20);
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (StajSistemi)");
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("tr-TR,tr;q=0.9");

        // 1) Formu aç (forms.gle kısa bağlantısı yönlendirmeyi kendisi izler).
        using var page = await client.GetAsync(formUrl);
        var finalUri = page.RequestMessage?.RequestUri?.AbsoluteUri ?? formUrl;
        var html = await page.Content.ReadAsStringAsync();

        var idMatch = Regex.Match(finalUri, @"/forms/d/e/([A-Za-z0-9_-]+)/");
        if (!idMatch.Success)
            return Fail("Form yayın bağlantısı bulunamadı. Formun 'Gönder' ekranındaki bağlantıyı (…/forms/d/e/…/viewform) girin.");
        var formId = idMatch.Groups[1].Value;

        // 2) Soruları sayfadan oku.
        List<Question> questions;
        try
        {
            questions = ParseQuestions(html);
        }
        catch (Exception)
        {
            return Fail("Form soruları okunamadı. Form herkese açık olmalı, giriş gerektirmemeli ve tek sayfalı olmalı.");
        }
        if (questions.Count == 0)
            return Fail("Formda yanıtlanabilir soru bulunamadı.");

        // 3) Başlıkları Ek-16 alanlarıyla eşleştir.
        var post = new List<KeyValuePair<string, string>>();
        var unmapped = new List<string>();
        var answered = 0;

        foreach (var q in questions)
        {
            var field = FindField(q.Title);
            var value = field?.Get(data);
            if (field == null || value == null || (value is string s && string.IsNullOrWhiteSpace(s)))
            {
                unmapped.Add(q.Title);
                continue;
            }

            if (q.Type == 9) // tarih sorusu: yıl, ay, gün ayrı gönderilir
            {
                if (value is DateTime date)
                {
                    post.Add(new($"entry.{q.EntryId}_year", date.Year.ToString()));
                    post.Add(new($"entry.{q.EntryId}_month", date.Month.ToString()));
                    post.Add(new($"entry.{q.EntryId}_day", date.Day.ToString()));
                    answered++;
                }
                else unmapped.Add(q.Title);
                continue;
            }

            var text = AsText(value);
            if (string.IsNullOrWhiteSpace(text)) { unmapped.Add(q.Title); continue; }

            if (q.Options.Count > 0) // çoktan seçmeli, açılır liste: seçeneklerden biriyle eşleşmeli
            {
                var option = PickOption(q.Options, text);
                if (option == null) { unmapped.Add(q.Title); continue; }
                text = option;
            }

            post.Add(new($"entry.{q.EntryId}", text));
            answered++;
        }

        if (answered == 0)
            return Fail("Formdaki hiçbir soru Ek-16 alanlarıyla eşleştirilemedi. Soru başlıkları 'Ad Soyad', 'T.C. Kimlik No' gibi olmalı.");

        // 4) Gönder.
        post.Add(new("fvv", "1"));
        post.Add(new("pageHistory", "0"));
        var fbzx = Regex.Match(html, @"name=""fbzx""\s+value=""(-?\d+)""");
        if (fbzx.Success) post.Add(new("fbzx", fbzx.Groups[1].Value));

        using var content = new FormUrlEncodedContent(post);
        using var resp = await client.PostAsync($"https://docs.google.com/forms/d/e/{formId}/formResponse", content);
        var body = await resp.Content.ReadAsStringAsync();

        var ok = body.Contains("Yanıtınız kaydedildi")
                 || body.Contains("Your response has been recorded")
                 || body.Contains("freebirdFormviewerViewResponseConfirmationMessage");

        if (!ok)
            return Fail("Form yanıtı kabul etmedi. Formda eşleşmeyen zorunlu bir soru olabilir: "
                        + (unmapped.Count > 0 ? string.Join(", ", unmapped) : "yok"));

        return new GoogleFormSubmitResult { Success = true, Answered = answered, Unmapped = unmapped };
    }

    // Sayfadaki FB_PUBLIC_LOAD_DATA_ dizisinden soru başlığı, giriş numarası, tür ve seçenekleri çıkarır.
    private static List<Question> ParseQuestions(string html)
    {
        const string marker = "FB_PUBLIC_LOAD_DATA_ = ";
        var start = html.IndexOf(marker, StringComparison.Ordinal);
        if (start < 0) throw new InvalidOperationException("Form verisi yok.");
        start += marker.Length;
        var end = html.IndexOf(";</script>", start, StringComparison.Ordinal);
        if (end < 0) throw new InvalidOperationException("Form verisi bitmiyor.");

        using var doc = JsonDocument.Parse(html.Substring(start, end - start));
        var result = new List<Question>();

        if (!TryAt(doc.RootElement, 1, out var form) || !TryAt(form, 1, out var items)
            || items.ValueKind != JsonValueKind.Array)
            return result;

        foreach (var item in items.EnumerateArray())
        {
            if (!TryAt(item, 1, out var title) || title.ValueKind != JsonValueKind.String) continue;
            if (!TryAt(item, 3, out var type) || type.ValueKind != JsonValueKind.Number) continue;
            if (!TryAt(item, 4, out var entries) || entries.ValueKind != JsonValueKind.Array) continue;
            if (!TryAt(entries, 0, out var entry)) continue;
            if (!TryAt(entry, 0, out var entryId) || entryId.ValueKind != JsonValueKind.Number) continue;

            var options = new List<string>();
            if (TryAt(entry, 1, out var opts) && opts.ValueKind == JsonValueKind.Array)
            {
                foreach (var o in opts.EnumerateArray())
                    if (TryAt(o, 0, out var label) && label.ValueKind == JsonValueKind.String)
                        options.Add(label.GetString() ?? "");
            }

            result.Add(new Question(title.GetString() ?? "", entryId.GetInt64(), type.GetInt32(), options));
        }
        return result;
    }

    private static bool TryAt(JsonElement e, int index, out JsonElement value)
    {
        value = default;
        if (e.ValueKind != JsonValueKind.Array || e.GetArrayLength() <= index) return false;
        value = e[index];
        return true;
    }

    private static FieldDef? FindField(string title)
    {
        var norm = Norm(title);
        return Fields.FirstOrDefault(f => f.Keywords.Any(k => norm.Contains(k)));
    }

    private static string? PickOption(List<string> options, string text)
    {
        var t = Norm(text);
        return options.FirstOrDefault(o => Norm(o) == t)
               ?? options.FirstOrDefault(o => Norm(o).Length > 0 && (Norm(o).Contains(t) || t.Contains(Norm(o))));
    }

    private static string? AsText(object? v) => v switch
    {
        null => null,
        DateTime d => d.ToString("dd.MM.yyyy"),
        bool b => b ? "Evet" : "Hayır",
        Nationality n => n == Nationality.TC ? "T.C." : "Yabancı",
        _ => v.ToString()
    };

    // Türkçe karakterleri sadeleştirir, harf ve rakam dışındakileri atar: "T.C. Kimlik No" -> "tckimlikno"
    private static string Norm(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return "";
        var sb = new StringBuilder();
        foreach (var c in s)
        {
            var x = c switch
            {
                'ı' or 'İ' or 'I' => 'i',
                'ğ' or 'Ğ' => 'g',
                'ü' or 'Ü' => 'u',
                'ş' or 'Ş' => 's',
                'ö' or 'Ö' => 'o',
                'ç' or 'Ç' => 'c',
                _ => char.ToLowerInvariant(c)
            };
            if (char.IsLetterOrDigit(x)) sb.Append(x);
        }
        return sb.ToString();
    }

    private static GoogleFormSubmitResult Fail(string error) => new() { Success = false, Error = error };
}