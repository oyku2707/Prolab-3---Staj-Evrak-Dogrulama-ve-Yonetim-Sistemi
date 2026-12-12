# Class diyagramı: servisler ve controller'lar

Alan modeli ve doğrulama sınıfları için `class-diyagrami.md` dosyasına bakın.

```mermaid
classDiagram
    class ICurrentUserService {
        <<interface>>
        +int? UserId
        +bool IsAdmin
    }
    class ClaimsCurrentUserService
    ICurrentUserService <|.. ClaimsCurrentUserService

    class IDocumentStatusService {
        <<interface>>
        +CanTransition(from, to) bool
        +Transition(document, to)
        +CanStudentModify(document) bool
        +AdminSet(document, to)
    }
    class DocumentStatusService {
        -Dictionary Allowed
    }
    IDocumentStatusService <|.. DocumentStatusService

    class IFileStorage {
        <<interface>>
        +SaveAsync(file) Task~string~
    }
    class FileStorage
    IFileStorage <|.. FileStorage

    class IDocumentService {
        <<interface>>
        +UploadAsync(studentId, file, entered, days) Task~UploadResult~
        +ReuploadAsync(documentId, studentId, file, entered, days) Task~UploadResult~
    }
    class DocumentService {
        -RunValidationAsync(document)
        -CheckFile(file) string
    }
    class UploadResult {
        +bool Success
        +string Error
        +int DocumentId
    }
    class EntryChecks {
        <<static>>
        +Validate(data) string
    }
    IDocumentService <|.. DocumentService
    DocumentService --> IFileStorage
    DocumentService --> IDocumentStatusService
    DocumentService --> IValidationService
    DocumentService ..> EntryChecks
    DocumentService ..> UploadResult

    class IAdminDocumentService {
        <<interface>>
        +DeleteAsync(documentId) Task~bool~
        +UpdateAsync(documentId, entered, file) Task~UploadResult~
        +RevalidateAsync(documentId) Task~UploadResult~
    }
    class AdminDocumentService
    IAdminDocumentService <|.. AdminDocumentService
    AdminDocumentService --> IFileStorage
    AdminDocumentService --> IValidationService
    AdminDocumentService --> IDocumentStatusService
    AdminDocumentService ..> EntryChecks

    class IValidationService {
        <<interface>>
        +ValidateAsync(documentId) Task~DocumentStatus~
    }

    class IAuthService {
        <<interface>>
        +LoginAsync(usernameOrEmail, password, ip) Task~LoginResult~
        +RegisterAsync(userName, email, studentNo, password) Task~RegisterResult~
    }
    class AuthService
    class IPasswordHasher {
        <<interface>>
        +Hash(password) string
        +Verify(password, hash) bool
    }
    class BcryptPasswordHasher
    class JwtService {
        +GenerateToken(userId, email, role, fullName) TokenResponseDto
    }
    IAuthService <|.. AuthService
    IPasswordHasher <|.. BcryptPasswordHasher
    AuthService --> IPasswordHasher
    AuthService --> JwtService

    class IDatasetReader {
        <<interface>>
        +Supports(extension) bool
        +Read(stream) IEnumerable~DatasetRow~
    }
    class CsvDatasetReader
    class DatasetImportService {
        +ImportAsync(stream, extension) Task~DatasetImportResult~
    }
    IDatasetReader <|.. CsvDatasetReader
    DatasetImportService o-- IDatasetReader

    class IEk17Service {
        <<interface>>
        +GenerateAsync(documentIds, preparedBy) Task~Ek17Result~
    }
    class Ek17Service
    class Ek17Result {
        +bool Success
        +string Error
        +Content
        +string FileName
    }
    IEk17Service <|.. Ek17Service
    Ek17Service ..> Ek17Result

    class IGoogleFormService {
        <<interface>>
        +TrySubmitAsync(document) Task
    }
    class GoogleFormService
    class IGoogleFormSubmitter {
        <<interface>>
        +SubmitAsync(formUrl, data) Task~GoogleFormSubmitResult~
    }
    class GoogleFormSubmitter
    IGoogleFormService <|.. GoogleFormService
    IGoogleFormSubmitter <|.. GoogleFormSubmitter
    GoogleFormService --> IGoogleFormSubmitter
    DocumentService --> IGoogleFormService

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
    IHolidayProvider <|.. HolidayProvider
    IInternshipDayCalculator <|.. InternshipDayCalculator
    InternshipDayCalculator --> IHolidayProvider
    DocumentService --> IInternshipDayCalculator
    HolidayImportService o-- IDatasetReader

    class TokenRevocationService {
        +RevokeAsync(jti) Task
        +IsRevokedAsync(jti) Task~bool~
    }

    class AppDbContext
    DocumentService --> AppDbContext
    AdminDocumentService --> AppDbContext
    AuthService --> AppDbContext
    DatasetImportService --> AppDbContext
    GoogleFormService --> AppDbContext
    Ek17Service --> AppDbContext
    HolidayProvider --> AppDbContext
    HolidayImportService --> AppDbContext
    TokenRevocationService --> AppDbContext

    class AuthController {
        +Login()
        +Register()
        +Logout()
        +AccessDenied()
    }
    class StudentController {
        +Index()
    }
    class DocumentsController {
        +Upload()
        +Report()
        +GoogleForm()
        +SendGoogleForm()
        +InternshipDays()
    }
    class AdminController {
        +Index()
        +Documents()
        +Completed()
        +Details()
        +Edit()
        +Revalidate()
        +Ek17()
        +Delete()
    }
    class DatasetController {
        +Upload()
    }
    class HomeController {
        +Index()
    }
    class HolidaysController {
        +Index()
        +Upload()
        +Delete()
    }
    class LockedAccountsController {
        +Index()
        +Unlock()
    }
    class ReportsController {
        +Excel()
    }
    class FilesController {
        +Download()
    }
    class StudentDatasetController {
        +Index()
        +Edit()
        +Delete()
    }
    AuthController --> IAuthService
    DatasetController --> DatasetImportService
    StudentController --> ICurrentUserService
    StudentController --> AppDbContext
    DocumentsController --> IDocumentService
    DocumentsController --> ICurrentUserService
    DocumentsController --> AppDbContext
    AdminController --> IAdminDocumentService
    AdminController --> ICurrentUserService
    AdminController --> AppDbContext
    HomeController --> ICurrentUserService
    AuthController --> TokenRevocationService
    DocumentsController --> IGoogleFormService
    DocumentsController --> IInternshipDayCalculator
    AdminController --> IEk17Service
    HolidaysController --> HolidayImportService
    HolidaysController --> AppDbContext
    LockedAccountsController --> AppDbContext
    ReportsController --> AppDbContext
    FilesController --> ICurrentUserService
    FilesController --> AppDbContext
    StudentDatasetController --> AppDbContext
```

`DocumentStatusService`, statü geçişlerini ve Tamamlandı kilidini tek yerde toplar (kapsülleme). `DocumentService` belgeyi doğrular ve belge Tamamlandı olursa `IGoogleFormService` ile bilgileri forma gönderir. `InternshipDayCalculator`, `IHolidayProvider`'dan aldığı resmi tatilleri düşerek staj gününü hesaplar. `Ek17Service` yalnızca Tamamlandı belgelerden Ek-17 üretir. Çıkışta `TokenRevocationService` JWT'nin kimliğini iptal listesine yazar. Servislerin tamamı arayüz üzerinden kullanılır (soyutlama), aynı arayüzün birden çok uygulaması vardır (çok biçimlilik).
