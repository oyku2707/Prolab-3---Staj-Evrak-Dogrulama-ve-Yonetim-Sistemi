using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;
using StajSistemi.Services.Ocr;

namespace StajSistemi.Services.Extractors;

// Görselden (JPEG/PNG) okunan piksellere erişim. OCR sonucundaki boyutla aynı olmalıdır.
internal sealed class PixelImage : IDisposable
{
    private readonly Image<Rgb24> _image;

    private PixelImage(Image<Rgb24> image) => _image = image;

    public int Width => _image.Width;
    public int Height => _image.Height;
    public Rgb24 this[int x, int y] => _image[x, y];

    // Görsel, OCR'ın gördüğü boyutta değilse (telefon fotoğraflarındaki EXIF dönüşü gibi) önce döndürmeyi dener.
    // Hâlâ uyuşmuyorsa null döner; konumlar piksellerle eşleşmeyeceği için analiz yapılmaz.
    public static PixelImage? Load(string path, int expectedWidth, int expectedHeight)
    {
        var image = Image.Load<Rgb24>(path);
        if (image.Width != expectedWidth || image.Height != expectedHeight)
        {
            image.Mutate(ctx => ctx.AutoOrient());
            if (image.Width != expectedWidth || image.Height != expectedHeight)
            {
                image.Dispose();
                return null;
            }
        }
        return new PixelImage(image);
    }

    public void Dispose() => _image.Dispose();
}

// Üç bölgedeki "mürekkep" miktarı (pt²) ve buna göre bayraklar. Öğrenci bölgesi bulunamadıysa StudentArea -1'dir.
internal readonly record struct MarkResult(
    bool EmployerMark, bool StudentFilled, bool AdvisorFilled,
    double EmployerArea, double StudentArea, double AdvisorArea);

// Fotoğraf/tarama üzerindeki imza-kaşe ve onay kutularının doluluğunu piksellerden anlar.
//
// OCR yalnızca yazı bulduğu için imza ve kaşeyi göremez (Google imza çizgisini bazen "M" harfi diye bile okur).
// Bu yüzden belirli bölgelerin pikselleri incelenir:
//   1) Bölge, sayfanın eğimi düzeltilmiş halinden örneklenir (OcrLayout ile aynı dönüşüm).
//   2) Kâğıttan belirgin koyu ya da renkli pikseller "mürekkep" sayılır.
//   3) Sadece şablonun kendi etiketleri (Adı, Soyadı, Tarih, İmza, Kaşe) silinir. Başka her OCR kelimesi
//      imza olabileceğinden silinmez.
//   4) Tablo çizgileri (bölgeyi boydan boya kesen satır/sütunlar) ve çok küçük lekeler atılır.
//   5) Kalan mürekkebin alanı yeterince büyükse bölge "dolu" sayılır.
// Eşikler, temiz görsel ile fotoğraf üzerinde; gölge, gürültü, bulanıklık ve JPEG sıkıştırması eklenerek denendi.
internal static class ImageMarkDetector
{
    // Şablon konumları (PDF noktası). Sol tablo kenarı 82'dedir (OcrLayout'taki sol etiket sütunuyla aynı).
    private const double TplLeft = 82;
    private const double LeftCellX0 = 80, LeftCellX1 = 310;      // "Öğrencinin onayı" kutusu
    private const double RightCellX0 = 316;                      // sağ kutuların sol kenarı
    private const double EmployerX1 = 575, AdvisorX1 = 568;
    private const double SplitX = 308;                           // sol/sağ onay kutusunu ayıran dikey sınır
    private const double EmployerTopGap = 24;                    // işveren başlığından imza kutusunun üstüne
    private const double ApprovalTopGap = 14, ApprovalBottomGap = 86;   // "Öğrencinin onayı" başlığından kutunun altına

    // Mürekkep ve eleme eşikleri
    private const double InkDelta = 60;          // kâğıttan bu kadar koyu piksel mürekkeptir
    private const double ChromaMin = 60;         // renkli mürekkep (mavi tükenmez, kırmızı kaşe)
    private const double LineCover = 0.45;       // bölgenin bu kadarını boydan boya kesen satır/sütun tablo çizgisidir
    private const double MinBlobPt2 = 1.5;       // bundan küçük lekeler gürültüdür
    private const double MinAreaPt2 = 8.0;       // toplam mürekkep alanı bundan küçükse bölge boş sayılır
    private const double WordPadPt = 2.0;        // silinen etiket kutusuna eklenen pay
    private const double LabelSim = 0.6;         // bir kelimenin şablon etiketi sayılması için benzerlik

    private static readonly string[] Labels = { "ADI", "SOYADI", "TARIH", "IMZA", "KASE" };

    // Ek-16'nın üç bölgesini ölçer. "ÖĞRENCİNİN ONAYI" satırı bulunamadıysa bölgeler belirsiz olduğundan null döner.
    public static MarkResult? Detect(PixelImage image, OcrResult ocr, PageLayout layout, double yEmployer, double yEnd)
    {
        if (yEnd >= 1e9) return null;

        var g = new Geometry(
            Math.Cos(layout.ThetaRadians), Math.Sin(layout.ThetaRadians),
            ocr.Width / 2.0, ocr.Height / 2.0,
            layout.Scale, layout.OffsetX, layout.Calibrated);
        var boxes = DeskewedBoxes(ocr, g);

        var employer = MeasureInk(image, g, boxes, RightCellX0, EmployerX1, yEmployer + EmployerTopGap, yEnd - 6);
        var advisor = MeasureInk(image, g, boxes, RightCellX0, AdvisorX1, yEnd + ApprovalTopGap, yEnd + ApprovalBottomGap);

        // Öğrenci kutusunun üstünde sabit "... arz ederim" paragrafı var. Onu saymamak için bölge,
        // "Tarih" / "İmza" etiket satırının hemen üstünden başlar. Etiket bulunamazsa bölge ölçülmez.
        var studentTop = StudentZoneTop(layout, yEnd);
        var student = studentTop is null
            ? -1
            : MeasureInk(image, g, boxes, LeftCellX0, LeftCellX1, studentTop.Value, yEnd + ApprovalBottomGap);

        return new MarkResult(
            employer >= MinAreaPt2, student >= MinAreaPt2, advisor >= MinAreaPt2,
            employer, student, advisor);
    }

    // Sol onay kutusunda "Tarih" ya da "İmza" etiketinin bulunduğu en üst satırın 5 pt üstü.
    private static double? StudentZoneTop(PageLayout layout, double yEnd)
    {
        double? best = null;
        foreach (var w in layout.Words)
        {
            if (w.X >= SplitX || w.Top <= yEnd + ApprovalTopGap) continue;

            var n = FormText.Normalize(w.Text);
            if (n.Length == 0) continue;
            if (Math.Max(WordSim(n, "TARIH"), WordSim(n, "IMZA")) < LabelSim) continue;

            if (best is null || w.Top < best.Value) best = w.Top;
        }
        return best is null ? null : best.Value - 5;
    }

    // Eğimi düzeltilmiş görüntü ile pt arasındaki dönüşüm (OcrLayout.Build'in tersi).
    private readonly record struct Geometry(
        double Cos, double Sin, double Cx, double Cy, double K, double X0, bool Calibrated)
    {
        public double DeskX(double xPt) => Calibrated ? X0 + (xPt - TplLeft) / K : xPt / K;
        public double DeskY(double topPt) => topPt / K;
    }

    // Eğimi düzeltilmiş piksel cinsinden bir OCR kelimesinin kutusu.
    private readonly record struct WordBox(bool IsTemplate, double Left, double Right, double Top, double Bottom);

    private static List<WordBox> DeskewedBoxes(OcrResult ocr, Geometry g)
    {
        var list = new List<WordBox>();
        foreach (var w in ocr.Words)
        {
            if (w.Vertices.Count == 0) continue;

            double minX = double.MaxValue, maxX = double.MinValue, minY = double.MaxValue, maxY = double.MinValue;
            foreach (var v in w.Vertices)
            {
                var dx = v.X - g.Cx;
                var dy = v.Y - g.Cy;
                var xd = dx * g.Cos + dy * g.Sin + g.Cx;
                var yd = -dx * g.Sin + dy * g.Cos + g.Cy;
                minX = Math.Min(minX, xd);
                maxX = Math.Max(maxX, xd);
                minY = Math.Min(minY, yd);
                maxY = Math.Max(maxY, yd);
            }
            list.Add(new WordBox(IsTemplateText(w.Text), minX, maxX, minY, maxY));
        }
        return list;
    }

    // Noktalama ya da şablonun etiketlerinden birine yeterince benzeyen kelime: bunlar silinir.
    // Ör. fotoğrafta "Adı:" -> "Ad", "İmza" -> "Imaa" okunabiliyor. Ama imza çizgisinin "M" okunması etiket sayılmaz.
    private static bool IsTemplateText(string text)
    {
        var n = FormText.Normalize(text);
        if (n.Length == 0) return true;
        foreach (var label in Labels)
            if (WordSim(n, label) >= LabelSim) return true;
        return false;
    }

    // İki kelimenin bütün olarak benzerliği: 0 (hiç) ile 1 (aynı) arası.
    private static double WordSim(string a, string b) =>
        1.0 - (double)FormText.Lev(a, b) / Math.Max(a.Length, b.Length);

    // Bölgedeki mürekkebin alanını pt² olarak verir.
    private static double MeasureInk(
        PixelImage image, Geometry g, List<WordBox> boxes,
        double x0Pt, double x1Pt, double t0Pt, double t1Pt)
    {
        var left = (int)Math.Floor(g.DeskX(x0Pt));
        var right = (int)Math.Ceiling(g.DeskX(x1Pt));
        var top = (int)Math.Floor(g.DeskY(t0Pt));
        var bottom = (int)Math.Ceiling(g.DeskY(t1Pt));
        var w = right - left;
        var h = bottom - top;
        if (w < 4 || h < 4 || (long)w * h > 4_000_000) return 0;

        // 1) Bölgeyi eğimi düzeltilmiş olarak örnekle: parlaklık ve renklilik.
        var lum = new double[w * h];
        var chroma = new double[w * h];
        for (var j = 0; j < h; j++)
        {
            for (var i = 0; i < w; i++)
            {
                var dx = left + i - g.Cx;
                var dy = top + j - g.Cy;
                var xo = (int)Math.Round(dx * g.Cos - dy * g.Sin + g.Cx);
                var yo = (int)Math.Round(dx * g.Sin + dy * g.Cos + g.Cy);

                double l = 255, c = 0;   // görselin dışı kâğıt sayılır
                if (xo >= 0 && xo < image.Width && yo >= 0 && yo < image.Height)
                {
                    var p = image[xo, yo];
                    l = 0.299 * p.R + 0.587 * p.G + 0.114 * p.B;
                    c = Math.Max(p.R, Math.Max(p.G, p.B)) - Math.Min(p.R, Math.Min(p.G, p.B));
                }
                lum[j * w + i] = l;
                chroma[j * w + i] = c;
            }
        }

        // 2) Kâğıt parlaklığı: bölgenin %80'lik dilimi (bölgenin çoğu boş kâğıttır).
        var hist = new int[256];
        foreach (var l in lum) hist[(int)Math.Clamp(Math.Round(l), 0, 255)]++;
        var target = (int)Math.Ceiling(lum.Length * 0.8);
        var acc = 0;
        double bg = 255;
        for (var v = 0; v < 256; v++)
        {
            acc += hist[v];
            if (acc >= target)
            {
                bg = v;
                break;
            }
        }

        // 3) Mürekkep: kâğıttan belirgin koyu ya da renkli pikseller.
        var ink = new bool[w * h];
        for (var idx = 0; idx < ink.Length; idx++)
            ink[idx] = lum[idx] < bg - InkDelta || (chroma[idx] > ChromaMin && lum[idx] < bg - 25);

        // 4) Şablonun etiketlerini sil.
        var pad = Math.Max(2, (int)Math.Round(WordPadPt / g.K));
        foreach (var b in boxes)
        {
            if (!b.IsTemplate) continue;
            var x0 = Math.Max(0, (int)Math.Floor(b.Left - pad) - left);
            var x1 = Math.Min(w, (int)Math.Ceiling(b.Right + pad) - left);
            var y0 = Math.Max(0, (int)Math.Floor(b.Top - pad) - top);
            var y1 = Math.Min(h, (int)Math.Ceiling(b.Bottom + pad) - top);
            for (var y = y0; y < y1; y++)
                for (var x = x0; x < x1; x++)
                    ink[y * w + x] = false;
        }

        // 5) Tablo çizgilerini sil: bölgeyi boydan boya kesen satırlar ve sütunlar. Çizgi biraz eğri ya da
        //    kırık olabileceğinden komşu satır/sütunlarla birlikte bakılır; bulanık çizgi için ±2 pikseli silinir.
        var rowCover = new double[h];
        for (var y = 0; y < h; y++)
        {
            var count = 0;
            for (var x = 0; x < w; x++)
            {
                for (var yy = Math.Max(0, y - 1); yy <= Math.Min(h - 1, y + 1); yy++)
                {
                    if (!ink[yy * w + x]) continue;
                    count++;
                    break;
                }
            }
            rowCover[y] = (double)count / w;
        }
        var colCover = new double[w];
        for (var x = 0; x < w; x++)
        {
            var count = 0;
            for (var y = 0; y < h; y++)
            {
                for (var xx = Math.Max(0, x - 1); xx <= Math.Min(w - 1, x + 1); xx++)
                {
                    if (!ink[y * w + xx]) continue;
                    count++;
                    break;
                }
            }
            colCover[x] = (double)count / h;
        }
        for (var y = 0; y < h; y++)
        {
            if (rowCover[y] < LineCover) continue;
            for (var yy = Math.Max(0, y - 2); yy <= Math.Min(h - 1, y + 2); yy++)
                for (var x = 0; x < w; x++)
                    ink[yy * w + x] = false;
        }
        for (var x = 0; x < w; x++)
        {
            if (colCover[x] < LineCover) continue;
            for (var xx = Math.Max(0, x - 2); xx <= Math.Min(w - 1, x + 2); xx++)
                for (var y = 0; y < h; y++)
                    ink[y * w + xx] = false;
        }

        // 6) Bağlı lekeleri say; küçük lekeleri (gürültü) atıp kalanın alanını topla.
        var minPixels = MinBlobPt2 / (g.K * g.K);
        var seen = new bool[w * h];
        var stack = new Stack<int>();
        long kept = 0;
        for (var start = 0; start < ink.Length; start++)
        {
            if (!ink[start] || seen[start]) continue;

            var size = 0;
            seen[start] = true;
            stack.Push(start);
            while (stack.Count > 0)
            {
                var cur = stack.Pop();
                size++;
                var py = cur / w;
                var px = cur % w;
                for (var ny = py - 1; ny <= py + 1; ny++)
                {
                    if (ny < 0 || ny >= h) continue;
                    for (var nx = px - 1; nx <= px + 1; nx++)
                    {
                        if (nx < 0 || nx >= w) continue;
                        var ni = ny * w + nx;
                        if (!ink[ni] || seen[ni]) continue;
                        seen[ni] = true;
                        stack.Push(ni);
                    }
                }
            }
            if (size >= minPixels) kept += size;
        }

        return kept * g.K * g.K;
    }
}
