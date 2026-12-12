# Class diyagramı: kimlik, güvenlik, veri seti ve resmi tatil

Genel servis ve controller yapısı için `class-diyagrami-servisler.md`, alan modeli için `class-diyagrami.md` dosyasına bakın. Bu dosya kimlik ve güvenlik, veri seti yönetimi ve staj günü hesabı sınıflarını gösterir.

```mermaid
classDiagram
    class User {
        <<abstract>>
        +int Id
        +string UserName
        +string Email
        +int FailedLoginCount
        +bool IsLocked
        +RegisterFailedLogin()
        +ResetFailedLogins()
        +Unlock()
    }
    class Student
    class Admin
    User <|-- Student
    User <|-- Admin

    class RevokedToken {
        +int Id
        +string Jti
        +DateTime RevokedAtUtc
        +DateTime ExpiresAtUtc
    }
    class TokenRevocationService {
        +RevokeAsync(jti) Task
        +IsRevokedAsync(jti) Task~bool~
    }
    class CookieSessionValidator {
        <<static>>
        +ValidateAsync(context) Task
    }
    class AuthController {
        +Login()
        +Register()
        +Logout()
    }
    class IAuthService {
        <<interface>>
    }
    AuthController --> IAuthService
    AuthController --> TokenRevocationService
    CookieSessionValidator ..> TokenRevocationService
    TokenRevocationService --> AppDbContext
    TokenRevocationService ..> RevokedToken

    class LockedAccountsController {
        +Index()
        +Unlock(id)
    }
    class LockedAccountRow {
        +int UserId
        +string UserName
        +int FailedLoginCount
        +DateTime LastAttemptUtc
    }
    LockedAccountsController --> AppDbContext
    LockedAccountsController ..> User : Unlock
    LockedAccountsController ..> LockedAccountRow

    class TcKimlikChecker {
        <<static>>
        +Validate(tc, nationality) string
    }
    class PhoneNormalizer {
        <<static>>
        +TryNormalize(input, normalized) bool
    }
    class IDatasetReader {
        <<interface>>
        +Supports(extension) bool
        +Read(stream) IEnumerable~DatasetRow~
    }
    class CsvDatasetReader
    IDatasetReader <|.. CsvDatasetReader
    class DatasetImportService {
        +ImportAsync(stream, extension) Task~DatasetImportResult~
    }
    class LastImportStore {
        +Save(fileName, result)
        +Get() LastImportInfo
    }
    class DatasetController {
        +Upload()
    }
    class StudentDatasetController {
        +Index(q)
        +Edit(id)
        +Delete(id)
        +DeleteConfirmed(id)
    }
    DatasetImportService o-- IDatasetReader
    DatasetImportService ..> TcKimlikChecker
    DatasetImportService ..> PhoneNormalizer
    DatasetImportService --> AppDbContext
    DatasetController --> DatasetImportService
    DatasetController --> LastImportStore
    StudentDatasetController --> LastImportStore
    StudentDatasetController --> AppDbContext
    StudentDatasetController ..> TcKimlikChecker
    StudentDatasetController ..> PhoneNormalizer
    class TcKimlikRule
    TcKimlikRule ..> TcKimlikChecker

    class IHolidayProvider {
        <<interface>>
        +GetHolidays(start, end) IReadOnlyList~DateTime~
    }
    class HolidayProvider
    class IInternshipDayCalculator {
        <<interface>>
        +Calculate(weekDays, start, end) int
    }
    class InternshipDayCalculator
    class HolidayImportService {
        +ImportAsync(stream, extension) Task~DatasetImportResult~
    }
    class HolidaysController {
        +Index()
        +Upload(file)
        +Delete(id)
    }
    class InternshipDaysRule
    IHolidayProvider <|.. HolidayProvider
    IInternshipDayCalculator <|.. InternshipDayCalculator
    InternshipDayCalculator --> IHolidayProvider
    HolidayProvider --> AppDbContext
    HolidayImportService o-- IDatasetReader
    HolidayImportService --> AppDbContext
    HolidaysController --> HolidayImportService
    HolidaysController --> AppDbContext
    InternshipDaysRule --> IInternshipDayCalculator

    class AppDbContext
```

`TcKimlikChecker` ve `PhoneNormalizer` tek yerde tutulur: hem belge doğrulama kuralı (`TcKimlikRule`) hem de veri seti yükleme ve düzenleme aynı mantığı kullanır (tekrarı önler). `IHolidayProvider` ve `IInternshipDayCalculator` arayüz olduğu için hesaplayıcı veri tabanı olmadan sahte bir tatil sağlayıcıyla test edilebilir (`StajSistemi.Tests`).
