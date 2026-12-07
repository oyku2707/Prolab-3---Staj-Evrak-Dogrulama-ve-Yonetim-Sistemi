using Microsoft.EntityFrameworkCore;
using StajSistemi.Data;
using StajSistemi.Domain.Entities;
using StajSistemi.Domain.Enums;
using StajSistemi.Domain.Interfaces;
using StajSistemi.Services.GoogleForms;

namespace StajSistemi.Services.Documents;

public class DocumentService : IDocumentService
{
    private static readonly string[] AllowedExtensions =
        { ".doc", ".docx", ".pdf", ".jpg", ".jpeg", ".png" };

    private const long MaxFileSize = 10 * 1024 * 1024; // 10 MB

    private readonly AppDbContext _db;
    private readonly IFileStorage _storage;
    private readonly IDocumentStatusService _status;
    private readonly IValidationService _validation;
    private readonly IInternshipDayCalculator _calculator;
    private readonly IGoogleFormService _googleForm;

    public DocumentService(AppDbContext db, IFileStorage storage,
        IDocumentStatusService status, IValidationService validation,
        IInternshipDayCalculator calculator, IGoogleFormService googleForm)
    {
        _db = db;
        _storage = storage;
        _status = status;
        _validation = validation;
        _calculator = calculator;
        _googleForm = googleForm;
    }

    public async Task<UploadResult> UploadAsync(int studentId, IFormFile? file, Ek16Data entered,
        InternshipDayInput? days = null)
    {
        var error = CheckFile(file) ?? EntryChecks.Validate(entered) ?? days?.Validate();
        if (error != null) return Fail(error);

        var path = await _storage.SaveAsync(file!);

        var document = new Document
        {
            StudentId = studentId,
            FilePath = path,
            FileType = Path.GetExtension(file!.FileName).ToLowerInvariant(),
            UploadedAt = DateTime.Now,
            Status = DocumentStatus.Yuklendi,
            EnteredData = entered
        };
        _db.Documents.Add(document);
        await _db.SaveChangesAsync();

        // Gün seçimi doğrulamadan ÖNCE kaydedilir (Kişi 2'nin kuralı seçimi okur).
        await SaveSelectionAsync(document.Id, days);

        await RunValidationAsync(document);
        return new UploadResult { Success = true, DocumentId = document.Id };
    }

    public async Task<UploadResult> ReuploadAsync(int documentId, int studentId, IFormFile? file, Ek16Data entered,
        InternshipDayInput? days = null)
    {
        var document = await _db.Documents
            .Include(d => d.Results)
            .FirstOrDefaultAsync(d => d.Id == documentId);

        if (document == null || document.StudentId != studentId)
            return Fail("Belge bulunamadı.");

        // Tamamlandı kilidi: sunucu tarafında engellenir.
        if (!_status.CanStudentModify(document))
            return Fail("Bu belge tamamlandı, değiştirilemez.");

        if (document.Status != DocumentStatus.HataliEksik)
            return Fail("Sadece Hatalı / Eksik belgeler yeniden yüklenebilir.");

        var error = CheckFile(file) ?? EntryChecks.Validate(entered) ?? days?.Validate();
        if (error != null) return Fail(error);

        _db.ValidationResults.RemoveRange(document.Results);
        document.FilePath = await _storage.SaveAsync(file!);
        document.FileType = Path.GetExtension(file!.FileName).ToLowerInvariant();
        document.UploadedAt = DateTime.Now;
        document.EnteredData = entered;

        _status.Transition(document, DocumentStatus.Yuklendi);
        await _db.SaveChangesAsync();

        await SaveSelectionAsync(document.Id, days);

        await RunValidationAsync(document);
        return new UploadResult { Success = true, DocumentId = document.Id };
    }

    // Gün seçimini kaydeder ve resmi tatilleri düşerek CalculatedDays'i hesaplar.
    // Seçim boşsa mevcut kayıt (varsa) olduğu gibi kalır.
    private async Task SaveSelectionAsync(int documentId, InternshipDayInput? days)
    {
        if (days == null || days.IsEmpty) return;

        var selection = await _db.InternshipDaySelections
            .FirstOrDefaultAsync(s => s.DocumentId == documentId);
        if (selection == null)
        {
            selection = new InternshipDaySelection { DocumentId = documentId };
            _db.InternshipDaySelections.Add(selection);
        }

        selection.WeekDays = days.WeekDaysString;
        selection.RangeStart = days.Start!.Value;
        selection.RangeEnd = days.End!.Value;
        selection.CalculatedDays = _calculator.Calculate(selection.WeekDays, selection.RangeStart, selection.RangeEnd);

        await _db.SaveChangesAsync();
    }

    // Yuklendi -> Inceleniyor -> doğrulama sonucu -> (Onaylandi ise) Tamamlandi
    private async Task RunValidationAsync(Document document)
    {
        _status.Transition(document, DocumentStatus.Inceleniyor);
        await _db.SaveChangesAsync();

        DocumentStatus suggested;
        try
        {
            suggested = await _validation.ValidateAsync(document.Id);
        }
        catch (Exception)
        {
            // Doğrulama çökerse belge İnceleniyor'da takılmasın: HataliEksik'e düş,
            // öğrenci yeniden yükleyebilsin.
            suggested = DocumentStatus.HataliEksik;
        }

        _status.Transition(document, suggested);

        if (document.Status == DocumentStatus.Onaylandi)
            _status.Transition(document, DocumentStatus.Tamamlandi);

        await _db.SaveChangesAsync();
        // Belge Tamamlandı olduysa ve form adresi kayıtlıysa bilgiler Google Form'a gönderilir.
        if (document.Status == DocumentStatus.Tamamlandi)
            await _googleForm.TrySubmitAsync(document);
    }

    private static string? CheckFile(IFormFile? file)
    {
        if (file == null || file.Length == 0)
            return "Lütfen bir dosya seçin. Boş dosya yüklenemez.";

        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (!AllowedExtensions.Contains(ext))
            return "Bu dosya biçimi kabul edilmiyor. İzin verilenler: .doc, .docx, .pdf, .jpg, .jpeg, .png";

        if (file.Length > MaxFileSize)
            return "Dosya boyutu en fazla 10 MB olabilir.";

        return null;
    }

    private static UploadResult Fail(string error) => new() { Success = false, Error = error };
}