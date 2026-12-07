namespace StajSistemi.Services.Ocr;

// Görüntü üzerindeki bir köşe noktası (piksel).
public sealed record OcrPoint(double X, double Y);

// OCR'ın bulduğu bir kelime ve dört köşesi (piksel).
// Köşe sırası: sol-üst, sağ-üst, sağ-alt, sol-alt (metnin kendi yönüne göre).
public sealed record OcrWord(string Text, IReadOnlyList<OcrPoint> Vertices);

// Bir görselin OCR sonucu: görüntü boyutu (piksel) ve kelimeler.
public sealed record OcrResult(int Width, int Height, IReadOnlyList<OcrWord> Words);

// Bir görselden kelimeleri ve konumlarını okuyan servis sözleşmesi.
// Gerçek uygulama Google Cloud Vision kullanır (GoogleVisionOcrClient).
public interface IOcrClient
{
    OcrResult Recognize(string imagePath);
}
