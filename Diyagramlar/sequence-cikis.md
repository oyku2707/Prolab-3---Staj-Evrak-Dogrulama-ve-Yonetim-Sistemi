# Çıkışta oturumu geçersiz kılma (sıralama diyagramı)

Kaynak kod: `AuthController.Logout`, `TokenRevocationService`, `CookieSessionValidator`, `RevokedToken`

Giriş sırasında JWT'nin `jti` değeri cookie'ye taşınır. Çıkışta bu değer `RevokedTokens` tablosuna yazılır. Sonraki her istekte cookie doğrulanırken `jti` bu tabloda aranır, bulunursa oturum reddedilir. Böylece cookie kopyalanmış olsa bile çıkıştan sonra çalışmaz.

```mermaid
sequenceDiagram
    actor Kullanici
    participant AC as AuthController
    participant TR as TokenRevocationService
    participant DB as AppDbContext
    participant CV as CookieSessionValidator

    Note over Kullanici,AC: 1. Çıkış
    Kullanici->>AC: POST /Auth/Logout
    AC->>AC: Cookie claim'lerinden jti oku
    AC->>TR: RevokeAsync(jti)
    TR->>DB: Süresi geçmiş iptal kayıtlarını sil
    TR->>DB: RevokedTokens'a ekle (Jti, RevokedAtUtc, ExpiresAtUtc = şimdi + 5 saat)
    AC->>AC: SignOutAsync (tarayıcıdaki cookie silinir)
    AC-->>Kullanici: Giriş sayfasına yönlendir

    Note over Kullanici,CV: 2. Kopyalanmış eski cookie ile sonraki istek
    Kullanici->>CV: İstek (cookie doğrulanırken OnValidatePrincipal çalışır)
    CV->>TR: IsRevokedAsync(jti)
    TR->>DB: RevokedTokens'ta bu jti var mı?
    DB-->>TR: var
    TR-->>CV: true
    CV->>CV: RejectPrincipal ve SignOutAsync
    CV-->>Kullanici: Giriş yapılmamış sayılır, giriş sayfasına yönlendirilir
```

İptal kaydı 5 saat tutulur: cookie 4 saat kullanılmazsa kendiliğinden düşer (sliding expiration), bu yüzden daha uzun tutmaya gerek yoktur. Süresi geçen kayıtlar bir sonraki çıkışta silinir.
