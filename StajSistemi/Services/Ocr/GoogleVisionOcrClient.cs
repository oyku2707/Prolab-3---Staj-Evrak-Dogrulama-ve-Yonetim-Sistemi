using Google.Cloud.Vision.V1;

namespace StajSistemi.Services.Ocr;

// Google Cloud Vision (DOCUMENT_TEXT_DETECTION) ile görselden kelime ve konum okur.
// Kimlik bilgisi koda yazılmaz: Google'ın "Application Default Credentials" yöntemi kullanılır
// (bilgisayarda bir kez "gcloud auth application-default login" yapılmış olmalıdır).
public sealed class GoogleVisionOcrClient : IOcrClient
{
    private readonly ILogger<GoogleVisionOcrClient> _logger;

    // İstemci ilk kullanımda kurulur. Böylece gcloud girişi olmayan bir bilgisayarda uygulama açılışta çökmez.
    // PublicationOnly: kurulum hata verirse sonuç saklanmaz, giriş yapıldıktan sonra yeniden denenebilir.
    private readonly Lazy<ImageAnnotatorClient> _client;

    public GoogleVisionOcrClient(ILogger<GoogleVisionOcrClient> logger)
    {
        _logger = logger;
        _client = new Lazy<ImageAnnotatorClient>(
            () => ImageAnnotatorClient.Create(),
            LazyThreadSafetyMode.PublicationOnly);
    }

    public OcrResult Recognize(string imagePath)
    {
        TextAnnotation? annotation;
        try
        {
            var image = Google.Cloud.Vision.V1.Image.FromFile(imagePath);
            var context = new ImageContext { LanguageHints = { "tr" } };
            annotation = _client.Value.DetectDocumentText(image, context);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Google Vision OCR çağrısı başarısız oldu: {File}", imagePath);
            throw new InvalidOperationException(
                "OCR servisine ulaşılamadı ya da kimlik doğrulaması yapılamadı. " +
                "İnternet bağlantısını ve 'gcloud auth application-default login' girişini kontrol edin.", ex);
        }

        var page = annotation?.Pages.FirstOrDefault();
        if (page is null)
            return new OcrResult(0, 0, Array.Empty<OcrWord>());

        var words = new List<OcrWord>();
        foreach (var block in page.Blocks)
        {
            foreach (var paragraph in block.Paragraphs)
            {
                foreach (var word in paragraph.Words)
                {
                    var vertices = word.BoundingBox?.Vertices;
                    if (vertices is null || vertices.Count != 4)
                        continue;

                    // Bir kelimenin metni, harflerinin (Symbols) birleşimidir.
                    var text = string.Concat(word.Symbols.Select(s => s.Text));
                    if (string.IsNullOrWhiteSpace(text))
                        continue;

                    words.Add(new OcrWord(text, vertices.Select(v => new OcrPoint(v.X, v.Y)).ToList()));
                }
            }
        }

        return new OcrResult(page.Width, page.Height, words);
    }
}
