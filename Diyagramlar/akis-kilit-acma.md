# Kilitli hesabı açma akışı

Kaynak kod: `LockedAccountsController.Index`, `LockedAccountsController.Unlock`, `User.Unlock`

Hesap, 5 hatalı girişten sonra `User.RegisterFailedLogin` ile kilitlenir (bkz. `akis-giris.md`). Kilidi yalnızca admin açar.

```mermaid
flowchart TD
    A(["Admin Kilitli Hesaplar sayfasını açar"]) --> B["IsLocked olan kullanıcılar listelenir (kullanıcı adı, e-posta, hatalı deneme sayısı, son deneme)"]
    B --> C{"Admin Kilidi aç düğmesine bastı mı?"}
    C -->|"hayır"| Z(["Bitiş"])
    C -->|"evet"| D{"Kullanıcı var ve hâlâ kilitli mi?"}
    D -->|"hayır"| E["Uyarı mesajı göster"]
    D -->|"evet"| F["User.Unlock: IsLocked = false, hatalı deneme sayacı sıfırlanır"]
    F --> G["İşlemi LoginAttempts tablosuna yaz (kimin kilidini hangi admin açtı)"]
    G --> H["SaveChanges, başarı mesajı göster"]
    E --> Z
    H --> I["Öğrenci doğru şifreyle giriş yapabilir"]
    I --> Z
```
