# Staj Evrak Doğrulama ve Yönetim Sistemi

Programlama Laboratuvarı III dönem projesi (2026-2027 Güz, Yazılım Mühendisliği). Öğrenci staj başvuru belgesini (Ek-16) siteye yükler ve aynı bilgileri bir form üzerinden de girer. Sistem belgedeki bilgiyi formdaki bilgiyle ve admin'in yüklediği veri setindeki öğrenci kaydıyla karşılaştırır, kuralları çalıştırır ve sonucu rapor olarak gösterir. Hata çıkmayan belge Tamamlandı olur. Öğrenci bir Google Form adresi kaydettiyse bilgiler forma gönderilmeye çalışılır. Admin başvuruları listeler, filtreler, düzenler ve yeniden doğrular, tamamlanan belgelerden Ek-17 üretir.

Vize raporu: [Rapor/rapor.pdf](Rapor/rapor.pdf)

## Teknolojiler

C# ve ASP.NET Core MVC (.NET 10), veri tabanı olarak MySQL, erişim için Entity Framework Core 9.0.0 ve Pomelo. Şifreler BCrypt ile hash'leniyor, oturum JWT taşıyan bir çerezle tutuluyor. Belge okumada .docx için DocumentFormat.OpenXml, PDF için UglyToad.PdfPig, JPEG ve PNG için Google Cloud Vision kullanılıyor. SixLabors.ImageSharp görselde imza ve kaşe alanlarındaki mürekkebi buluyor. .doc dosyaları LibreOffice ile .docx'e çevriliyor. Arayüz Razor ve Bootstrap, birim testleri xUnit ile yazıldı (`StajSistemi.Tests`).

EF Core ve Pomelo paketlerini `9.0.0` sürümüne sabitledik, yükseltince paket sürümleri çakışıyor. `MySqlConnector` (2.6.1) ve `Microsoft.Bcl.Cryptography` (10.0.16) güvenlik uyarıları yüzünden ayrıca sabitlendi.

## Kurulum

Bilgisayarda .NET 10 SDK, MySQL ve Git olmalı. `.doc` dosyaları için LibreOffice, JPEG ve PNG okumak için Google Cloud CLI (`gcloud`) gerekir, ikisi de isteğe bağlı.

```
git clone https://github.com/oyku2707/Prolab-3---Staj-Evrak-Dogrulama-ve-Yonetim-Sistemi.git
cd Prolab-3---Staj-Evrak-Dogrulama-ve-Yonetim-Sistemi/StajSistemi
dotnet tool install --global dotnet-ef --version 9.0.0
```

MySQL'de boş bir veri tabanı açın:

```sql
CREATE DATABASE staj_sistemi CHARACTER SET utf8mb4;
```

Bağlantı bilgisi, JWT anahtarı ve admin şifresi repoda tutulmuyor, her bilgisayarda user-secrets ile tanımlanıyor. Komutları `StajSistemi.csproj` dosyasının olduğu klasörde çalıştırın, büyük harfli yerlere kendi değerlerinizi yazın:

```
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=localhost;Port=3306;Database=staj_sistemi;User=root;Password=SIFRENIZ;"
dotnet user-secrets set "Jwt:Key" "EN-AZ-32-KARAKTERLIK-RASTGELE-BIR-METIN"
dotnet user-secrets set "Seed:AdminPassword" "ADMIN-SIFRENIZ"
```

`Jwt:Key` en az 32 karakter olmalı, yoksa giriş hata verir. `Seed:AdminPassword`, ilk açılışta oluşturulan `admin` kullanıcısının şifresi. Şifrede `;` ve `"` kullanmayın, komut satırında sorun çıkarıyor. Tabloları kurup uygulamayı başlatın:

```
dotnet ef database update
dotnet run --launch-profile https
```

Tarayıcıda `https://localhost:7124` adresini açın. Giriş çerezi yalnızca HTTPS üzerinden gidiyor ve uygulama HTTP isteklerini HTTPS'e yönlendiriyor, bu yüzden `http://localhost:5049` ile giriş yapılamaz. Tarayıcı "Bu bağlantı özel değil" derse ya da terminalde `The ASP.NET Core developer certificate is not trusted` uyarısı çıkıyorsa geliştirme sertifikasına güvenin, sonra tarayıcıyı kapatıp açın ve uygulamayı yeniden başlatın:

```
dotnet dev-certs https --trust
```

Düzelmezse önce `dotnet dev-certs https --clean`, sonra yine `--trust` çalıştırın (Linux'ta `--trust` desteklenmiyor). Tabloları her zaman migration ile kurun, elle kurulan tablolar migration ile çakışıyor.

LibreOffice standart kurulum yollarında ya da `PATH` içinde aranıyor. Başka bir yerdeyse yolu `dotnet user-secrets set "LibreOffice:Path" "<soffice yolu>"` ile verebilirsiniz.

Görsel okuma için Google'ın "Application Default Credentials" yöntemi kullanılıyor, kimlik bilgisi koda ya da repoya yazılmıyor. Bilgisayarda bir kez `gcloud auth application-default login` çalıştırılmış olmalı, Cloud Vision API'si açık bir Google Cloud projesi ve internet bağlantısı gerekir. Okunan sonuç görselin SHA-256 özetiyle `Uploads/ocr-cache` klasörüne kaydedilir, aynı görsel tekrar yüklenince Google'a gidilmez. Giriş yapılmamışsa yalnızca JPEG ve PNG okunamaz, raporda "Belge okunamadı" yazar.

Birim testleri (staj günü hesabı, telefon biçimi, T.C. kimlik algoritması):

```
cd ../StajSistemi.Tests
dotnet test
```

## İlk kullanım

1. `admin` kullanıcı adı ve `Seed:AdminPassword` değeriyle giriş yapın.
2. **Veri Seti Yükle** sayfasından `StajSistemi/Data/students.csv` dosyasını yükleyin (10 öğrenci kaydı). Aynı dosyayı tekrar yüklerseniz öğrenci numarası aynı olan kayıtlar güncellenir, hesap bağlantısı bozulmaz.
3. Resmi tatiller (2026-2027) uygulama her açıldığında eksikse kendiliğinden ekleniyor. İsterseniz **Resmi Tatiller** sayfasından CSV ile kendi listenizi yükleyebilirsiniz (ilk satır `Date,Name`, tarihler `dd.MM.yyyy` ya da `yyyy-MM-dd`).
4. Çıkış yapıp **Kayıt Ol**'dan bir öğrenci hesabı açın. Öğrenci numarası olarak veri setindeki bir numarayı (örneğin `220229001`) yazarsanız veri setindeki kayıt hesaba bağlanır.
5. Öğrenci olarak **Evrak Yükle**'den `StajSistemi/TestBelgeleri` içindeki bir belgeyi yükleyin ve formu doldurun. Staj günü kuralı için formdaki **Staj günü seçimi** kartından günleri ve tarih aralığını seçin.

Sistem formu belgeyle karşılaştırdığı için formu belgedeki değerlerin aynısıyla doldurun, yoksa belge Hatalı / Eksik olur ve raporda hangi alanın tutmadığı yazar. Başarılı yolu görmek için `ornek3_gelecek.docx` kullanın: `220229001` numaralı öğrenciyle yükleyin ve Staj günü seçimi kartında Pazartesi-Cuma ile 15.02.2027 - 05.03.2027 aralığını seçin. Belge Tamamlandı olur (raporda 41 geçen kontrol, hata ve uyarı yok). Başlangıç tarihi 15.02.2027 olduğu için bu belge en geç 16.01.2027'de yüklenmeli, çünkü Teslim tarihi kuralı belgenin başlangıçtan en az 30 gün önce teslim edilmesini ister.

`ornek1.docx`, `ornek3_ahmet.docx` ve `ornek3_ahmet.pdf` dosyalarındaki tarihler (01.07.2026 - 30.07.2026) geçmişte kaldığı için Teslim tarihi hatasıyla Hatalı / Eksik oluyor. `ornek2_hatali.docx` başka hatalar içeriyor (örneğin 31.02.2026 gibi geçersiz bir tarih). Desteklenen biçimler `.docx`, `.doc`, metin tabanlı `.pdf`, `.jpg`, `.jpeg` ve `.png`, diğer uzantılar (`.txt`, `.exe` gibi), boş dosyalar ve 10 MB üstü dosyalar yüklenirken reddediliyor. Depoda JPEG ve PNG örneği yok, Ek-16 şablonunun fotoğrafı ya da taramasıyla deneyebilirsiniz.

## Nasıl çalışıyor

Belge şu statülerden geçer: Yüklendi, İnceleniyor, Hatalı/Eksik (düzeltilip yeniden yüklenir), Onaylandı, Tamamlandı. Geçişleri `DocumentStatusService` denetliyor. Yalnızca hata düzeyindeki sonuçlar belgeyi Hatalı / Eksik yapar, uyarılar raporda görünür ama belge yine Tamamlanabilir. Tamamlandı bir belgeyi öğrenci değiştiremez ve silemez (kontrol sunucu tarafında), admin düzenleyebilir, yeniden doğrulayabilir ve silebilir.

Her kural `ValidationRuleBase`'den türüyor. Kurallar: kimlik numarası (T.C. algoritması, yabancı için `99` ile başlama), telefon (`+90 xxx xxx xx xx`), e-posta, adres (Mahalle, Cadde/Sokak, Bina No, Daire No, İlçe/İl sırasıyla), mühendis sayısı (boş ya da 1'in altı hata, 5'in altı uyarı), öğretim yılı (`2025-2026 Bahar` biçimi, ardışık yıllar), teslim tarihi, staj günü (belgedeki gün sayısı, seçilen günler ve tarih aralığından resmi tatiller düşülerek hesaplanan sayıyla aynı olmalı, gün seçilmemişse uyarı), işveren ve onay alanları (işveren bölümü dolu, imza ve kaşe var, öğrenci ve danışman onay kısımları boş), form ile belge karşılaştırması ve veri seti karşılaştırması. Veri seti karşılaştırması yalnızca uyarı üretiyor ve öğrenci raporunda görünmüyor, admin belge detayında görülüyor.

JPEG ve PNG belgeler `GoogleVisionOcrClient` ile okunuyor, `CachingOcrClient` sonucu önbellekte tutuyor. `ImageFieldExtractor` kelimeleri konumlarına göre alanlara atıyor: fotoğrafın eğimini düzeltiyor ve etiketleri bulanık eşleştiriyor. `ImageMarkDetector` işveren, öğrenci ve danışman alanlarında mürekkep olup olmadığına bakıyor. PDF okuyucu da yazıların konumuna göre çalıştığı için Ek-16 şablonunun düzenini bekliyor.

Öğrenci belge sayfasında Google Form adresini kaydeder (`docs.google.com` ya da `forms.gle`, başka adres uyarıyla reddedilir). Belge Tamamlandı olunca sistem formu açıp soru başlıklarını Ek-16 alanlarıyla eşleştirmeye ve yanıtı göndermeye çalışıyor. Form herkese açık, giriş istemeyen ve tek sayfalı olmalı, soru başlıkları "Ad Soyad", "T.C. Kimlik No" gibi olmalı. Aynı belge iki kez gönderilmiyor, hata olursa belgeye yazılıyor ve **Şimdi gönder / Yeniden gönder** düğmesi çıkıyor. Admin **Tamamlananlar** sayfasında belgeleri seçip `Templates/Ek17.xlsx` şablonundan Ek-17 üretir (en fazla 17 öğrenci). `/Reports/Excel` filtreye uyan başvuruların Excel raporunu indirir.

Rol adları `ROLE_STUDENT` ve `ROLE_ADMIN`. Öğrenci `/Student`, `/Documents/Upload`, `/Documents/Report/{id}` ve `/Documents/GoogleForm/{id}` sayfalarını kullanır ve yalnızca kendi belgesini görür. Admin `/Admin` (özet), `/Admin/Documents`, `/Admin/Completed`, `/Dataset/Upload`, `/StudentDataset`, `/Holidays` ve `/LockedAccounts` sayfalarını kullanır. Yetkisiz erişimde 403 sayfası açılıyor ve 3 saniye sonra girişe yönlendiriyor.

5 hatalı girişte hesap kilitleniyor (admin **Kilitli Hesaplar** sayfasından açar), her deneme `LoginAttempts` tablosuna yazılıyor. Çerez `Secure`, `HttpOnly` ve `SameSite=Lax`, JWT ve çerez 4 saat geçerli. Çıkışta JWT'nin `jti` değeri iptal listesine yazılıyor, çerez kopyalanmış olsa bile geçersiz kalıyor. `UserName` ve `Email` benzersiz.

## Proje yapısı

```
Diyagramlar/          Mermaid diyagramları
Rapor/                Vize raporu (PDF)
StajSistemi.Tests/    xUnit birim testleri
StajSistemi/
  Controllers/        Auth, Student, Documents, Admin, Dataset, StudentDataset, Holidays,
                      LockedAccounts, Reports, Files, Home
  Views/, wwwroot/    Razor ekranları, Bootstrap ve diğer statik dosyalar
  Models/, DTOs/      Ekrana özel ViewModel sınıfları, giriş ve sonuç nesneleri
  Domain/             Entities, Enums, Interfaces
  Validation/         Doğrulama altyapısı, Rules/ altında kurallar
  Services/           Kimlik, Documents, Dataset, Extractors, Ocr, GoogleForms, Holidays
  Helpers/, Extensions/  Telefon biçimi, T.C. algoritması, statü görünümü, claim yardımcıları
  Data/               AppDbContext, DbSeeder, students.csv
  Migrations/         Tablo planları
  Templates/          Ek17.xlsx
  TestBelgeleri/      Örnek Ek-16 belgeleri
  Uploads/            Yüklenen belgeler ve OCR önbelleği (git'e girmez)
```

NYP prensipleri: `User` içindeki `PasswordHash`, `FailedLoginCount` ve `IsLocked` alanları `private set`, yalnızca `RegisterFailedLogin` ve `Unlock` gibi metotlarla değişiyor (kapsülleme). `ValidationResult` alanları `init`. `User` soyut bir sınıf, servisler ve kurallar `IValidationRule`, `IDocumentFieldExtractor`, `IOcrClient`, `IFileStorage` gibi arayüzler üzerinden kullanılıyor (soyutlama). `Student` ve `Admin` `User`'dan, tüm kurallar `ValidationRuleBase`'den türüyor (kalıtım). `Role` her alt sınıfta farklı değer döndürüyor, doğrulama servisi tüm `IValidationRule` nesnelerini aynı çağrıyla çalıştırıyor, belge okuyucu dosya uzantısına göre `IDocumentFieldExtractor` uygulamaları arasından seçiliyor, `IOcrClient` için `GoogleVisionOcrClient` ve onu saran `CachingOcrClient` var (çok biçimlilik).

Diyagramlar GitHub'da çizilmiş olarak açılıyor. Use case: [use-case](Diyagramlar/use-case.md). Class: [alan modeli ve doğrulama](Diyagramlar/class-diyagrami.md), [servisler ve controller'lar](Diyagramlar/class-diyagrami-servisler.md), [kimlik ve veri](Diyagramlar/class-diyagrami-kimlik-veri.md). Veri tabanı: [ER](Diyagramlar/er-diyagrami.md). Durum: [belge statüleri](Diyagramlar/durum-diyagrami.md). Sıralama: [yükleme](Diyagramlar/sequence-yukleme.md), [çıkış](Diyagramlar/sequence-cikis.md). Akış: [belge](Diyagramlar/akis-belge.md), [giriş](Diyagramlar/akis-giris.md), [kilit açma](Diyagramlar/akis-kilit-acma.md), [kayıt](Diyagramlar/akis-kayit.md), [veri seti](Diyagramlar/akis-veriseti.md), [staj günü](Diyagramlar/akis-staj-gunu.md), [Ek-17](Diyagramlar/akis-ek17.md), [OCR](Diyagramlar/akis-ocr.md).

## Bilinen sınırlamalar

Görsel okuma internet ve `gcloud` girişi ister, az sayıda örnek görselle denendi ve çok eğik ya da bozuk fotoğraflarda bir alan kaçabilir. El yazısı alanların okunma kalitesi Google Cloud Vision'a bağlı. OCR, yükleme isteğinin içinde çalışıyor, ayrı bir arka plan kuyruğu yok. Taranmış (görüntü) PDF okunamıyor. İmza ve kaşe tespiti yalnızca mürekkep olup olmadığına bakıyor, işveren alanında mürekkep varsa ikisi de var sayılıyor. `.doc` desteği LibreOffice'e bağlı, denendi ve çalışıyor. Depoda `.doc` örneği yok.

Google Form gönderimi gerçek bir formla denendi. Yalnızca tek sayfalı ve giriş istemeyen formlarda çalışıyor. Adres kontrolü yalnızca alan adına bakıyor, formun gerçekten açılıp açılmadığı gönderim sırasında anlaşılıyor.

Staj günü seçimi isteğe bağlı: seçilmezse gün sayısı doğrulanamıyor, kural uyarı veriyor ve belgedeki gün sayısı yanlış olsa bile belge Tamamlandı olabilir. Mühendis sayısı 5'in altındaysa rapor mezun olunan bölümü ister ama bunu girmek için bir form alanı yok. Doğrulama beklenmedik şekilde çökerse belge Hatalı / Eksik'e düşüyor ve sebep rapora değil terminal loguna yazılıyor. Kayıtta yalnızca öğrenci numarası eşleşmesi aranıyor, e-posta eşleşmesi şart değil ve veri setinde olmayan bir öğrenci numarasıyla da kayıt olunabiliyor. Zaman damgaları karışık: belge yükleme ve Google Form gönderim zamanı yerel saatle (`DateTime.Now`), giriş denemeleri, token iptali ve veri seti kaydı UTC ile saklanıyor. ImageSharp 4.x, Release derlemesi için Six Labors lisansı istiyor, Debug derlemede çalışıyor ve "No Six Labors license found" uyarısı veriyor.

## Geliştiriciler

| Ad Soyad | Hat | Sorumluluk |
|---|---|---|
| Sena Aygün | Kişi 1 | Kimlik, güvenlik, veri seti: giriş, şifre hash'leme, kilit, roller, kayıt, veri seti yükleme |
| Öykü Ertuna | Kişi 2 | Doğrulama motoru: kurallar, .docx, PDF ve görsel (OCR) okuma, karşılaştırmalar, ortak veri modeli |
| Fatih Mutlu | Kişi 3 | Arayüz, evrak yükleme, statü akışı, rapor ekranı, admin sayfaları |
