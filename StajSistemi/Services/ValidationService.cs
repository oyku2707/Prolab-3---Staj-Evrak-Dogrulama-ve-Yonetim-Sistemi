using Microsoft.EntityFrameworkCore;
using StajSistemi.Data;
using StajSistemi.Domain.Entities;
using StajSistemi.Domain.Enums;
using StajSistemi.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using StajSistemi.Validation;

namespace StajSistemi.Services;

public class ValidationService : IValidationService
{
    private readonly IEnumerable<IValidationRule> _rules;
    private readonly IEnumerable<IDocumentFieldExtractor> _extractors;
    private readonly AppDbContext _db;
    private readonly ILogger<ValidationService> _logger;

    public ValidationService(
        IEnumerable<IValidationRule> rules,
        IEnumerable<IDocumentFieldExtractor> extractors,
        AppDbContext db,
        ILogger<ValidationService> logger)
    {
        _rules = rules;
        _extractors = extractors;
        _db = db;
        _logger = logger;
    }

    public List<ValidationResult> RunRules(ValidationContext context)
    {
        var results = new List<ValidationResult>();

        foreach (var rule in _rules)
            results.AddRange(rule.Validate(context));

        return results;
    }

    public async Task<DocumentStatus> ValidateAsync(int documentId)
    {
        var document = await _db.Documents
            .Include(d => d.Results)
            .FirstOrDefaultAsync(d => d.Id == documentId);

        if (document is null)
            throw new ArgumentException($"Belge bulunamadı (Id: {documentId}).");
       
        document.ExtractedData = null;
        var results = new List<ValidationResult>();

        var extension = Path.GetExtension(document.FilePath);
        var extractor = _extractors.FirstOrDefault(e => e.Supports(extension));

        if (extractor is null)
        {
            results.Add(ReadFailure("Bu dosya biçimi otomatik okunamıyor."));
        }
        else
        {
            try
            {
                document.ExtractedData = extractor.Extract(document.FilePath);
            }
            catch (Exception ex)
            {
                // Sebebi terminalde görünsün (bozuk dosya, LibreOffice yok, şablon farklı vb.).
                _logger.LogWarning(ex, "Belge okunamadı. Belge Id: {DocumentId}, dosya: {File}", documentId, document.FilePath);
                results.Add(ReadFailure("Belge okunamadı, dosya bozuk ya da beklenen biçimde olmayabilir."));
            }
        }

        if (results.Count == 0)
        {
            var profile = await _db.StudentProfiles
                .FirstOrDefaultAsync(p => p.StudentId == document.StudentId);

            // Öğrencinin yükleme formunda seçtiği staj günleri (yoksa null).
            var selection = await _db.InternshipDaySelections
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.DocumentId == document.Id);

            var context = new ValidationContext
            {
                Data = document.ExtractedData ?? new Ek16Data(),
                Entered = document.EnteredData,
                Profile = profile,
                SubmissionDate = document.UploadedAt,
                SelectedWeekDays = selection is null ? new List<DayOfWeek>() : ParseWeekDays(selection.WeekDays),
                SelectedRangeStart = selection?.RangeStart,
                SelectedRangeEnd = selection?.RangeEnd,
                CalculatedDays = selection?.CalculatedDays
            };

            results.AddRange(RunRules(context));
        }

        _db.ValidationResults.RemoveRange(document.Results);

        foreach (var r in results)
        {
            _db.ValidationResults.Add(new ValidationResultRecord
            {
                DocumentId = document.Id,
                RuleName = r.RuleName,
                FieldName = r.FieldName,
                IsValid = r.IsValid,
                Severity = r.Severity,
                Message = r.Message,
                Suggestion = r.Suggestion
            });
        }

        await _db.SaveChangesAsync();

        var hasError = results.Any(r => !r.IsValid && r.Severity == Severity.Error);
        return hasError ? DocumentStatus.HataliEksik : DocumentStatus.Onaylandi;
    }

    // Veritabanındaki "Monday,Tuesday" biçimini DayOfWeek listesine çevirir; tanınmayan parçalar atlanır.
    private static List<DayOfWeek> ParseWeekDays(string weekDays) =>
        weekDays
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(part => Enum.TryParse<DayOfWeek>(part, ignoreCase: true, out var day) ? (DayOfWeek?)day : null)
            .Where(day => day.HasValue)
            .Select(day => day!.Value)
            .Distinct()
            .ToList();

    private static ValidationResult ReadFailure(string message) => new()
    {
        RuleName = "Belge okuma",
        FieldName = "Dosya",
        IsValid = false,
        Severity = Severity.Error,
        Message = message
    };
}