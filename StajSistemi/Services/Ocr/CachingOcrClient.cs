using System.Security.Cryptography;
using System.Text.Json;

namespace StajSistemi.Services.Ocr;

// OCR sonucunu diske saklayan sarmalayıcı. Aynı görsel (içeriği birebir aynı dosya) ikinci kez okunduğunda
// Google'a gidilmez. Böylece hem ücretsiz kota harcanmaz hem de internet olmasa bile daha önce okunmuş
// görseller çalışır (sunum için sigorta).
//
// Anahtar, dosyanın içeriğinin SHA-256 özetidir. Yüklenen dosyalar her seferinde yeni bir adla saklandığı için
// dosya adı yerine içeriğe bakılır. Başarısız ya da boş sonuçlar saklanmaz.
public sealed class CachingOcrClient : IOcrClient
{
    // OCR ayarları (dil ipucu gibi) değişirse sürümü artırın; eski kayıtlar bir daha kullanılmaz.
    private const string CacheVersion = "v1";

    private readonly IOcrClient _inner;
    private readonly string _cacheFolder;
    private readonly ILogger<CachingOcrClient> _logger;

    public CachingOcrClient(IOcrClient inner, string cacheFolder, ILogger<CachingOcrClient> logger)
    {
        _inner = inner;
        _cacheFolder = cacheFolder;
        _logger = logger;
    }

    public OcrResult Recognize(string imagePath)
    {
        string? cacheFile = null;
        try
        {
            cacheFile = CacheFileFor(imagePath);
            if (File.Exists(cacheFile))
            {
                var cached = JsonSerializer.Deserialize<OcrResult>(File.ReadAllText(cacheFile));
                if (cached is { Width: > 0 } && cached.Words.Count > 0)
                {
                    _logger.LogInformation("OCR sonucu önbellekten alındı: {Cache}", Path.GetFileName(cacheFile));
                    return cached;
                }
            }
        }
        catch (Exception ex)
        {
            // Bozuk ya da okunamayan kayıt: yok say, görseli yeniden oku.
            _logger.LogWarning(ex, "OCR önbelleği okunamadı, görsel yeniden okunacak: {File}", imagePath);
        }

        var result = _inner.Recognize(imagePath);

        if (cacheFile is not null && result.Width > 0 && result.Words.Count > 0)
            TrySave(cacheFile, result);

        return result;
    }

    private string CacheFileFor(string imagePath)
    {
        var hash = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(imagePath)));
        return Path.Combine(_cacheFolder, $"{CacheVersion}-{hash}.json");
    }

    // Önbelleğe yazamamak okumayı bozmamalı. Önce geçici dosyaya yazılır, sonra yerine taşınır;
    // iki istek aynı anda yazsa bile yarım bir dosya oluşmaz.
    private void TrySave(string cacheFile, OcrResult result)
    {
        try
        {
            Directory.CreateDirectory(_cacheFolder);
            var temp = $"{cacheFile}.{Guid.NewGuid():N}.tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(result));
            File.Move(temp, cacheFile, overwrite: true);
            _logger.LogInformation("OCR sonucu önbelleğe yazıldı: {Cache}", Path.GetFileName(cacheFile));
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "OCR sonucu önbelleğe yazılamadı: {Cache}", cacheFile);
        }
    }
}
