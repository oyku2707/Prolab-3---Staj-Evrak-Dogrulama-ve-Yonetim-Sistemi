# Staj Evrak Doğrulama ve Yönetim Sistemi

Programlama Laboratuvarı III, 2026-2027 Güz, Yazılım Mühendisliği.

Öğrenci, staj başvuru belgesi olan **Ek-16**'yı siteye yükler ve aynı belgenin bilgilerini bir form üzerinden de girer. Sistem belgeyi okur (`.docx`, `.doc` ve metin tabanlı PDF doğrudan, JPEG ve PNG Google Cloud Vision ile OCR yaparak), belgeden okunan bilgi ile formdaki bilgiyi ve admin'in yüklediği veri setindeki resmi öğrenci kaydını karşılaştırır, kuralları çalıştırır ve sonucu rapor olarak gösterir. Hatasız belge **Tamamlandı** statüsüne geçer ve öğrenci Google Form adresini kaydettiyse bilgiler forma otomatik gönderilir. Admin tüm başvuruları listeler, filtreler, inceler, düzenler, yeniden doğrular ve siler; Tamamlanan belgelerden **Ek-17** (.xlsx) üretir ve filtreye uyan başvuruların Excel raporunu indirir.

## Rapor

Vize raporu (IEEE biçiminde): [rapor.pdf](Rapor/rapor.pdf)

## Teknolojiler

| Teknoloji | Kullanım |
|---|---|
| C#, .NET 10, ASP.NET Core MVC | Uygulama ve arayüz (Razor) |
| Entity Framework Core 9.0.0 + Pomelo MySQL 9.0.0 | Veri tabanı erişimi ve migration |
| MySQL 8 | Veri tabanı |
| BCrypt.Net-Next | Şifre hash'leme |
| JWT + cookie kimlik doğrulama | Oturum ve rol taşıma |
| DocumentFormat.OpenXml | .docx okuma, Ek-17 ve Excel raporu (.xlsx) üretme |
| UglyToad.PdfPig | Metin tabanlı (taranmamış) .pdf okuma |
| Google.Cloud.Vision.V1 | JPEG ve PNG belgelerden metin ve kelime konumlarını okuma (OCR) |
| SixLabors.ImageSharp | Görselde imza, kaşe ve onay alanlarındaki mürekkebi tespit etme |
| LibreOffice (isteğe bağlı) | .doc dosyasını .docx'e çevirmek için |
| xUnit | Birim testleri (`StajSistemi.Tests`) |
| Bootstrap | Arayüz |

EF Core ve Pomelo paketleri `9.0.0` sürümüne sabittir, yükseltmeyin (paket sürüm çakışması çıkar). Proje yine .NET 10 üzerinde çalışır. Pomelo'nun getirdiği `MySqlConnector` güvenlik açığı nedeniyle `2.6.1`'e, `Microsoft.Bcl.Cryptography` da `10.0.16`'ya doğrudan sabitlenmiştir.

## Kurulum

### 1. Gerekenler

.NET 10 SDK, MySQL Community Server, Git. Migration komutları için bir kerelik:

```
dotnet tool install --global dotnet-ef --version 9.0.0
```

İsteğe bağlı: `.doc` dosyaları için LibreOffice, JPEG ve PNG okumak için Google Cloud CLI (`gcloud`).

### 2. Depoyu indirin

```
git clone https://github.com/oyku2707/Prolab-3---Staj-Evrak-Do-rulama-ve-Y-netim-Sistemi.git
cd Prolab-3---Staj-Evrak-Do-rulama-ve-Y-netim-Sistemi/StajSistemi
```

### 3. Veri tabanını açın

MySQL Workbench ya da konsolda:

```sql
CREATE DATABASE staj_sistemi CHARACTER SET utf8mb4;
```

### 4. Gizli ayarlar (user-secrets)

Şifre ve anahtarlar repoya girmez, her bilgisayarda ayrı tanımlanır. Komutları `StajSistemi.csproj` dosyasının bulunduğu klasörde çalıştırın. Değerleri kendiniz belirleyin, `SIFRENIZ` gibi yer tutucuları değiştirin.

```
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=localhost;Port=3306;Database=staj_sistemi;User=root;Password=SIFRENIZ;"
dotnet user-secrets set "Jwt:Key" "EN-AZ-32-KARAKTERLIK-RASTGELE-BIR-METIN"
dotnet user-secrets set "Seed:AdminPassword" "ADMIN-SIFRENIZ"
```

| Ayar | Ne için |
|---|---|
| `ConnectionStrings:DefaultConnection` | MySQL bağlantısı (zorunlu) |
| `Jwt:Key` | JWT imza anahtarı, en az 32 karakter (zorunlu, yoksa giriş hata verir) |
| `Seed:AdminPassword` | İlk admin hesabının şifresi (uygulama ilk açılışta `admin` kullanıcısını bu şifreyle oluşturur) |

Şifrede `;` ya da `"` kullanmayın, komut satırında sorun çıkarır.

### 5. Tabloları kurun ve çalıştırın

```
dotnet ef database update
dotnet build
dotnet run --launch-profile https
```

Tarayıcıda `https://localhost:7124` adresini açın. Giriş çerezi yalnızca HTTPS üzerinden gönderilir (`Secure`, `SameSite=Lax`) ve uygulama HTTP isteklerini HTTPS'e yönlendirir. Bu yüzden `http://localhost:5049` ile giriş yapılamaz, sayfa giriş ekranına geri döner. Tarayıcı "Bu bağlantı özel değil" uyarısı verirse geliştirme sertifikasına bir kez güvenin:

```
dotnet dev-certs https --trust
```

Uygulamayı başlattığınızda terminalde `The ASP.NET Core developer certificate is not trusted` uyarısı çıkıyorsa sertifikaya henüz güvenilmemiştir ve tarayıcı güvenlik hatası verir. Komutu çalıştırdıktan sonra tarayıcıyı tamamen kapatıp açın ve uygulamayı yeniden başlatın, uyarı artık çıkmamalıdır. Düzelmezse önce `dotnet dev-certs https --clean`, ardından yine `--trust` çalıştırın. Linux'ta `--trust` desteklenmez.

Kod değiştirdikten sonra uygulamayı durdurup (`Ctrl + C`) yeniden çalıştırın. Tabloları her zaman migration ile kurun, elle kurulmuş tablolar migration ile çakışır.

### 6. Görsel (OCR) okuma için Google girişi (isteğe bağlı)

JPEG ve PNG belgeler Google Cloud Vision ile okunur. Kimlik bilgisi koda ya da repoya yazılmaz, Google'ın "Application Default Credentials" yöntemi kullanılır. Bilgisayarda bir kez giriş yapılmış olmalı, Cloud Vision API'si etkin bir Google Cloud projesi bulunmalı ve internet bağlantısı olmalıdır:

```
gcloud auth application-default login
```

Okunan sonuç görselin SHA-256 özetiyle `Uploads/ocr-cache` klasöründe saklanır (git'e girmez). Aynı görsel tekrar yüklenince Google'a gidilmez, internet olmadan da çalışır. Giriş yapılmamışsa yalnızca JPEG ve PNG okunamaz, raporda "Belge okunamadı" görünür ve belge Hatalı / Eksik olur. `.docx`, `.doc` ve PDF etkilenmez.

### 7. Testler

```
cd ../StajSistemi.Tests
dotnet test
```

Testler staj günü hesabı, telefon biçimi ve T.C. kimlik algoritması için yazılmıştır.

## İlk kullanım

1. `admin` kullanıcı adı ve `Seed:AdminPassword` değeri ile giriş yapın.
2. **Veri Seti Yükle** sayfasından `StajSistemi/Data/students.csv` dosyasını yükleyin. Dosya bilerek hatalı satırlar içerir, reddedilen satırlar numarasıyla listelenir. Aynı dosyayı yeniden yüklerseniz öğrenci numarası aynı olan kayıtlar güncellenir (hesap bağlantısı bozulmaz), veri setindeki bir düzeltme bu şekilde uygulanır.
3. Resmi tatiller (2026-2027) uygulama her açıldığında eksikse kendiliğinden eklenir, ayrıca yüklemeniz gerekmez. **Resmi Tatiller** sayfasından listeyi görebilir, isterseniz kendi listenizi CSV olarak yükleyebilirsiniz (ilk satır `Date,Name`, tarihler `dd.MM.yyyy` ya da `yyyy-MM-dd`). Aynı tarih varsa adı güncellenir, yoksa eklenir. Staj günü sayısı hesabında bu tarihler çıkarılır.
4. Çıkış yapıp **Kayıt Ol**'dan öğrenci hesabı açın. Öğrenci numarası olarak veri setindeki bir numarayı (örneğin `220229001`) girerseniz profil hesabınıza bağlanır.
5. Öğrenci olarak **Evrak Yükle**'den `StajSistemi/TestBelgeleri` klasöründeki örnek belgelerden birini yükleyin ve formu doldurun. Staj günlerini ve tarih aralığını **Staj günü seçimi** kartından belirtin, gün sayısı kuralı bununla çalışır.

Test belgelerinde dikkat: sistem formdaki bilgiyi belgeyle karşılaştırır. Formu belgenin içindeki değerlerle aynen doldurmazsanız belge **Hatalı / Eksik** olur, raporda hangi alanın uyuşmadığı yazar. Telefonlar belgede `+90 xxx xxx xx xx` biçiminde olmalıdır.

| Dosya | Beklenen sonuç |
|---|---|
| `ornek1.docx` (form belgeyle aynı doldurulursa) | Form ve belge karşılaştırması tutar. Tarihleri geçmişte kaldığı için **Teslim tarihi** hatası verir, belge Hatalı / Eksik olur (aşağıdaki nota bakın) |
| `ornek2_hatali.docx` | Hatalı / Eksik |
| `ornek3_ahmet.docx` ve `ornek3_ahmet.pdf` (öğrenci numarası `220229001` ile kayıtlı hesap, form belgeyle aynı doldurulursa) | Form, belge ve veri seti karşılaştırması tutar. Tarihleri geçmişte kaldığı için **Teslim tarihi** hatası verir, belge Hatalı / Eksik olur (aşağıdaki nota bakın) |
| `ornek3_gelecek.docx` (öğrenci numarası `220229001` ile kayıtlı hesap, form belgeyle aynı doldurulur, **Staj günü seçimi** kartında Pazartesi-Cuma ve 15.02.2027 - 05.03.2027 seçilir) | **Tamamlandı**: tüm kontroller geçer (raporda 41 geçen kontrol, 0 hata, 0 uyarı). Başlangıç tarihi 15.02.2027 olduğu için belge en geç 16.01.2027'de yüklenmelidir, sonrasında Teslim tarihi kuralı hata verir |
| `.txt`, `.exe` gibi uzantılar | Yükleme reddedilir, uyarı gösterilir |
| `.jpg`, `.jpeg`, `.png` | OCR ile okunur (bölüm 6'daki Google girişi ve internet gerekir). Depoda örnek görsel yoktur, Ek-16 şablonunun fotoğrafı ya da taraması beklenir |

Teslim tarihi notu: belgedeki staj başlangıç tarihi, belgeyi yüklediğiniz günden en az 30 gün sonra değilse **Teslim tarihi** kuralı hata verir. `ornek1.docx` ve `ornek3_ahmet` dosyalarının tarihleri (01.07.2026 - 30.07.2026) geçmişte kaldığı için bu kural onlarda raporda hata olarak görünür, bu beklenen davranıştır. **Tamamlandı** sonucunu görmek için `ornek3_gelecek.docx` kullanın ya da başlangıç tarihi en az 30 gün sonra olan kendi belgenizi hazırlayın. Staj günü kuralı da girilen günlere ve tarih aralığına bağlıdır.

Desteklenen biçimler: `.docx`, `.doc` (LibreOffice gerekir), metin tabanlı `.pdf`, `.jpg`, `.jpeg` ve `.png`. PDF okuyucu yazıların sayfadaki konumuna göre çalıştığı için Ek-16 şablonunun düzenini bekler. Fotoğraftan veya taramadan üretilmiş (görüntü) PDF'ler okunamaz.

## Roller ve sayfalar

| Rol | Yapabilecekleri |
|---|---|
| Öğrenci (`ROLE_STUDENT`) | Kayıt, giriş, Ek-16 yükleme, rapor görüntüleme, hatalı belgeyi yeniden yükleme, staj günü seçme, Google Form adresini kaydetme ve gönderimi izleme |
| Admin (`ROLE_ADMIN`) | Veri seti yükleme ve yönetimi, resmi tatil yönetimi, kilitli hesapları açma, tüm başvuruları listeleme ve filtreleme, Tamamlananlar sekmesi, belge detayı (formda girilen, belgeden okunan, veri setindeki bilgi yan yana), belge düzenleme, yeniden doğrulama, silme, Ek-17 üretme, Excel raporu indirme |

| Sayfa | Adres |
|---|---|
| Giriş / Kayıt / Çıkış | `/Auth/Login`, `/Auth/Register`, `/Auth/Logout` (POST) |
| Yetkisiz erişim | `/Auth/AccessDenied` (403, 3 saniye sonra girişe yönlendirir) |
| Öğrenci belge listesi | `/Student` |
| Evrak yükle | `/Documents/Upload` |
| Rapor | `/Documents/Report/{id}` |
| Google Form URL | `/Documents/GoogleForm/{id}` |
| Belge dosyasını indirme | `/Files/Download/{id}` |
| Admin özet (sayılar, son 7 gün, en sık başarısız kurallar) | `/Admin` |
| Admin başvurular (filtre, sayfalama) | `/Admin/Documents` |
| Admin tamamlananlar ve Ek-17 üretme | `/Admin/Completed`, `/Admin/Ek17` |
| Admin detay / düzenle / yeniden doğrula | `/Admin/Details/{id}`, `/Admin/Edit/{id}`, `/Admin/Revalidate/{id}` (POST) |
| Excel raporu (filtreye uyan başvurular) | `/Reports/Excel` |
| Veri seti yükle / yönetimi | `/Dataset/Upload`, `/StudentDataset` |
| Resmi tatiller | `/Holidays` |
| Kilitli hesaplar | `/LockedAccounts` |

Öğrenci yalnızca kendi belgesini görebilir. Admin sayfalarına öğrenciyle girilirse 403 döner.

## Belge statü akışı

```
Yüklendi → İnceleniyor → Hatalı/Eksik → (düzeltilip yeniden yüklenir) → Onaylandı → Tamamlandı
```

Geçişler `DocumentStatusService` içinde tek yerde denetlenir, geçersiz geçiş hata verir. **Tamamlandı** belge öğrenci tarafından değiştirilemez ve silinemez, bu kontrol sunucu tarafındadır. Admin Tamamlandı belgeyi düzenleyebilir, yeniden doğrulayabilir ve silebilir. Hatalı/Eksik belge yeniden yüklenirken aynı kayıt güncellenir ve form eski bilgilerle dolu gelir. Admin düzenlemesi statüye dokunmaz, sonuçları ve statüyü güncellemek için **Yeniden doğrula** düğmesi kullanılır.

## Doğrulama kuralları

Her kural `ValidationRuleBase`'den türer. Sonuçlar **Hata** ya da **Uyarı** düzeyindedir. Yalnızca hata belgeyi Hatalı / Eksik yapar, uyarılar raporda görünür ama belge yine Tamamlanabilir.

| Kural | Ne kontrol eder |
|---|---|
| Kimlik numarası | 11 hane, T.C. için ilk hane 0 olamaz ve algoritma, yabancı için `99` ile başlama |
| Telefon biçimi | `+90 xxx xxx xx xx` |
| E-posta biçimi | Öğrenci, işyeri ve işveren e-postaları |
| Adres | İkametgâh ve işyeri adresi Mahalle, Cadde/Sokak, Bina No, Daire No ve sonda İlçe/İl parçalarını bu sırayla ve eksiksiz içermeli |
| Mühendis sayısı | Boş ya da 1'in altı hata, 5'in altı uyarı (mühendisin mezun olduğu bölüm belirtilmeli) |
| Öğretim yılı | `2025-2026 Bahar` biçiminde, ardışık iki yıl ve Güz, Bahar ya da Yaz. Staj tarihleri bu öğretim yılının (1 Eylül - 31 Ağustos) içinde kalmalı |
| Teslim tarihi | Belge staj başlangıcından en az 30 gün önce teslim edilmeli, değilse stajın başlayabileceği en erken tarih önerilir |
| Staj günü | Belgedeki gün sayısı, seçilen günler ve tarih aralığından resmi tatiller düşülerek hesaplanan sayıyla aynı olmalı. Belgedeki tarihler seçilen aralıkta olmalı. Gün seçilmemişse uyarı verir. Belgede "hafta sonu çalışılıyor: Hayır" yazarken Cumartesi ya da Pazar seçilmişse de uyarı verir |
| İşveren ve onay alanları | İşveren bölümü tam dolu olmalı, kaşe ve imza bulunmalı. Öğrenci ve staj danışmanı onay kısımları boş olmalı |
| Form ve belge karşılaştırma | Formdaki bilgi ile belgeden okunan bilgi |
| Veri seti karşılaştırma | Belgedeki bilgi ile veri setindeki resmi kayıt (uyarı düzeyinde, admin detayında ayrı gösterilir, öğrenci raporunda gizlidir) |

Yükleme sırasında dosya biçimi (`.doc`, `.docx`, PDF, JPEG, PNG), boş dosya ve 10 MB sınırı kontrol edilir. Belge okunamazsa (bozuk dosya, LibreOffice ya da Google girişi yok) rapora "Belge okunamadı" yazılır.

## Görsel (OCR) okuma

JPEG ve PNG belgeler şu adımlarla okunur:

1. `IOcrClient` arayüzünü `GoogleVisionOcrClient` uygular (Google Cloud Vision, `DOCUMENT_TEXT_DETECTION`). Bunu `CachingOcrClient` sarar: aynı görsel için sonuç `Uploads/ocr-cache` klasöründen gelir.
2. `ImageFieldExtractor` kelimeleri konumlarına göre okur: fotoğrafın eğimini düzeltir, sütunları kalibre eder, etiketleri ("ADI", "TARİH" gibi) bulanık eşleştirerek her etiketin değerini bulur.
3. `ImageMarkDetector` görselin piksellerine bakarak işveren imza/kaşe alanında ve öğrenci ile danışman onay alanlarında mürekkep olup olmadığını belirler. İşveren alanında mürekkep varsa imza ve kaşe ikisi de var sayılır (PDF okuyucuyla aynı mantık).

El yazısı alanların okunma kalitesi Google Cloud Vision'a bağlıdır.

## Google Form ve Ek-17

**Google Form:** Öğrenci, belge sayfasından staj evrakı teslim Google Form'unun adresini kaydeder. Adres `docs.google.com` ya da `forms.gle` değilse pop-up uyarı çıkar. Belge **Tamamlandı** olunca belgedeki bilgiler forma otomatik gönderilir. Form soruları sayfadan okunup bilgilerle eşleştirilir, bu yüzden form tek sayfalı ve giriş gerektirmeyen bir form olmalıdır. Aynı belge iki kez gönderilmez. Gönderim başarısız olursa hata belgeye yazılır ve **Şimdi gönder / Yeniden gönder** düğmesi görünür.

**Ek-17:** Admin, **Tamamlananlar** sayfasında belgeleri seçip Ek-17 üretir. Çıktı `Templates/Ek17.xlsx` şablonundan oluşturulur (en fazla 17 öğrenci) ve yalnızca Tamamlandı belgeler seçilebilir. Ayrıca `/Reports/Excel`, filtreye uyan başvuruların raporunu Excel olarak indirir.

## Oturum ve güvenlik

- Şifreler BCrypt ile hash'lenir. 5 hatalı girişte hesap kilitlenir, her deneme `LoginAttempts` tablosuna yazılır. Admin, **Kilitli Hesaplar** sayfasından kilidi açar.
- Giriş, JWT içeren bir çerezle yapılır (JWT 4 saat geçerlidir). Çıkışta JWT'nin kimliği (`jti`) iptal listesine yazılır, çerez kopyalanmış olsa bile artık geçersizdir.
- Çerez `Secure` ve `SameSite=Lax` işaretlidir, uygulama HTTPS'e yönlendirir.
- `UserName` ve `Email` sütunları benzersizdir. Kayıtta tekrar kontrolü kodda da yapılır, kullanıcıya anlaşılır mesaj verilir.
- Yetkisiz erişimde 403 sayfası açılır ve 3 saniye sonra girişe yönlendirir.

## Proje yapısı

```
Diyagramlar/          Mermaid diyagram dosyaları
Rapor/                Vize raporu (PDF)
StajSistemi.Tests/    xUnit birim testleri
StajSistemi/
  Controllers/        Ekran mantığı (Auth, Student, Documents, Admin, Dataset, StudentDataset,
                      Holidays, LockedAccounts, Reports, Files, Home)
  Views/              Razor ekranları
  Models/             Ekrana özel ViewModel sınıfları
  DTOs/               Giriş, kayıt ve veri seti sonuç nesneleri
  Domain/             Entities, Enums, Interfaces (ortak çekirdek)
  Validation/         Doğrulama altyapısı ve Rules/ altında tek tek kurallar
  Services/           İş mantığı (Auth, Documents, Dataset, Extractors, Ocr, GoogleForms, Holidays)
  Helpers/            Telefon biçimi, T.C. kimlik algoritması, statü görünümü
  Data/               AppDbContext, DbSeeder, örnek veri seti (students.csv)
  Migrations/         Tablo planları
  Templates/          Ek-17 Excel şablonu (Ek17.xlsx)
  TestBelgeleri/      Örnek Ek-16 belgeleri
  Uploads/            Yüklenen belgeler ve OCR önbelleği (git'e girmez)
```

## NYP prensipleri

| Prensip | Örnek |
|---|---|
| Kapsülleme | `User` içinde `PasswordHash`, `FailedLoginCount`, `IsLocked` alanları `private set`, yalnızca `RegisterFailedLogin`, `Unlock` gibi metotlarla değişir. `DocumentStatusService` geçişleri ve Tamamlandı kilidini içinde tutar. `ValidationResult` alanları `init` |
| Soyutlama | `abstract User`, `IValidationRule`, `IDocumentFieldExtractor`, `IOcrClient`, `IValidationService`, `ICurrentUserService`, `IDocumentService`, `IFileStorage`, `IGoogleFormSubmitter` |
| Kalıtım | `Student : User`, `Admin : User`, her kural `ValidationRuleBase`'den türer |
| Çok biçimlilik | `Role` override'ları, doğrulama servisinin tüm `IValidationRule` nesnelerini aynı çağrıyla çalıştırması, `IDatasetReader` ve `IDocumentFieldExtractor` için uzantıya göre uygulama seçimi, `IOcrClient` için `GoogleVisionOcrClient` ve onu saran `CachingOcrClient` |

## Diyagramlar

| Dosya | İçerik |
|---|---|
| [use-case.md](Diyagramlar/use-case.md) | Use case |
| [class-diyagrami.md](Diyagramlar/class-diyagrami.md) | Class: alan modeli, doğrulama ve belge okuyucular |
| [class-diyagrami-servisler.md](Diyagramlar/class-diyagrami-servisler.md) | Class: servisler ve controller'lar |
| [class-diyagrami-kimlik-veri.md](Diyagramlar/class-diyagrami-kimlik-veri.md) | Class: kimlik ve veri sınıfları |
| [er-diyagrami.md](Diyagramlar/er-diyagrami.md) | Veri tabanı (ER) |
| [durum-diyagrami.md](Diyagramlar/durum-diyagrami.md) | UML durum: belge statüleri |
| [sequence-yukleme.md](Diyagramlar/sequence-yukleme.md) | UML sıralama: belge yükleme |
| [sequence-cikis.md](Diyagramlar/sequence-cikis.md) | UML sıralama: çıkış |
| [akis-belge.md](Diyagramlar/akis-belge.md) | Akış: yükleme ve doğrulama |
| [akis-giris.md](Diyagramlar/akis-giris.md) | Akış: giriş ve kilitleme |
| [akis-kilit-acma.md](Diyagramlar/akis-kilit-acma.md) | Akış: kilit açma |
| [akis-kayit.md](Diyagramlar/akis-kayit.md) | Akış: kayıt |
| [akis-veriseti.md](Diyagramlar/akis-veriseti.md) | Akış: veri seti yükleme |
| [akis-staj-gunu.md](Diyagramlar/akis-staj-gunu.md) | Akış: staj günü hesabı |
| [akis-ek17.md](Diyagramlar/akis-ek17.md) | Akış: Ek-17 üretimi |
| [akis-ocr.md](Diyagramlar/akis-ocr.md) | Akış: görsel (OCR) okuma |

GitHub bu dosyaları açınca diyagramları çizilmiş olarak gösterir.

## Bilinen sınırlamalar

- Görsel okuma Google Cloud Vision'a bağlıdır: internet ve `gcloud` girişi gerekir, çok bozuk ya da eğik çekilmiş fotoğraflarda alan kaçabilir. Okuyucu Ek-16 şablonunun düzenine göre ayarlandı ve az sayıda örnek görselle denendi.
- OCR, yükleme isteği içinde eşzamanlı çalışır, ayrı bir arka plan kuyruğu yoktur.
- İmza ve kaşe tespiti mürekkep olup olmadığına bakar. İşveren alanında mürekkep varsa ikisi de var sayılır, imza ile kaşe birbirinden ayırt edilmez.
- ImageSharp 4.x, Release derlemesi için Six Labors lisansı ister. Debug derlemede çalışır ve "No Six Labors license found" uyarısı verir.
- Taranmış (görüntü) PDF okunamaz.
- Google Form gönderimi yalnızca tek sayfalı, giriş gerektirmeyen formlarda çalışır. Adres kontrolü biçime bakar (`docs.google.com`, `forms.gle`), formun açılıp açılmadığı gönderim sırasında anlaşılır.
- Doğrulama beklenmedik şekilde çökerse belge İnceleniyor'da takılmasın diye Hatalı/Eksik'e düşer. Bu durumda sebep rapora yazılmaz, terminalde loglanır.
- Kayıtta yalnızca öğrenci numarası eşleşmesi aranır, e-posta eşleşmesi şart değildir.
- Zaman damgaları karışıktır: belge yükleme ve Google Form gönderim zamanı yerel saatle (`DateTime.Now`), giriş denemeleri, token iptali ve veri seti kaydı UTC ile saklanır.
- Mühendis sayısı 5'in altındaysa rapor mezun olunan bölümü belirtmeyi ister, ama bu bilgiyi girmek için ayrı bir form alanı yoktur.
- Yükleme formunda staj günü seçimi isteğe bağlıdır. Gün seçilmeden yüklenen belgede gün sayısı doğrulanamaz, kural yalnızca uyarı verir. Bu yüzden belgedeki gün sayısı yanlış olsa bile, başka hata yoksa belge Tamamlandı olabilir.

## Geliştiriciler

| Ad Soyad | Hat | Sorumluluk |
|---|---|---|
| Sena Aygün | Kişi 1 | Kimlik, güvenlik, veri seti: giriş, şifre hash'leme, kilit, roller, kayıt, veri seti yükleme |
| Öykü Ertuna | Kişi 2 | Doğrulama motoru: kurallar, .docx, PDF ve görsel (OCR) okuma, karşılaştırmalar, ortak veri modeli |
| Fatih Mutlu | Kişi 3 | Arayüz, evrak yükleme, statü akışı, rapor ekranı, admin sayfaları |
