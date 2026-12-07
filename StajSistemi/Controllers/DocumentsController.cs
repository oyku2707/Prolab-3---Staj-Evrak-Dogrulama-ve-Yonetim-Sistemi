using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StajSistemi.Data;
using StajSistemi.Domain.Entities;
using StajSistemi.Domain.Enums;
using StajSistemi.Domain.Interfaces;
using StajSistemi.Models;
using StajSistemi.Services;
using StajSistemi.Services.Documents;
using StajSistemi.Services.GoogleForms;

namespace StajSistemi.Controllers;

[Authorize(Roles = "ROLE_STUDENT,ROLE_ADMIN")]
public class DocumentsController : Controller
{
    private readonly IDocumentService _documents;
    private readonly ICurrentUserService _currentUser;
    private readonly AppDbContext _db;
    private readonly IInternshipDayCalculator _calculator;
    private readonly IGoogleFormService _googleForm;

    public DocumentsController(IDocumentService documents, ICurrentUserService currentUser,
        AppDbContext db, IInternshipDayCalculator calculator, IGoogleFormService googleForm)
    {
        _documents = documents;
        _currentUser = currentUser;
        _db = db;
        _calculator = calculator;
        _googleForm = googleForm;
    }

    [HttpGet]
    public async Task<IActionResult> Upload(int? id)
    {
        var model = new UploadViewModel();

        if (id != null)
        {
            var document = await _db.Documents.FirstOrDefaultAsync(d => d.Id == id);
            if (document == null || document.StudentId != _currentUser.UserId)
                return NotFound();
            if (document.Status != DocumentStatus.HataliEksik)
                return RedirectToAction("Report", new { id });

            model.DocumentId = document.Id;
            model.Entered = document.EnteredData ?? new();

            // Önceki gün seçimi varsa forma doldur.
            var selection = await _db.InternshipDaySelections
                .FirstOrDefaultAsync(s => s.DocumentId == document.Id);
            if (selection != null)
            {
                model.SelectedDays = selection.WeekDays
                    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                    .ToList();
                model.RangeStart = selection.RangeStart;
                model.RangeEnd = selection.RangeEnd;
            }
        }

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Upload(UploadViewModel model)
    {
        if (_currentUser.UserId is not int studentId)
            return Unauthorized();

        var days = new InternshipDayInput
        {
            Days = model.SelectedDays,
            Start = model.RangeStart,
            End = model.RangeEnd
        };

        var result = model.DocumentId is int docId
            ? await _documents.ReuploadAsync(docId, studentId, model.File, model.Entered, days)
            : await _documents.UploadAsync(studentId, model.File, model.Entered, days);

        if (!result.Success)
        {
            ViewBag.Error = result.Error;
            return View(model);
        }

        return RedirectToAction("Report", new { id = result.DocumentId });
    }

    [HttpGet]
    public async Task<IActionResult> Report(int id)
    {
        var document = await _db.Documents
            .Include(d => d.Results)
            .FirstOrDefaultAsync(d => d.Id == id);

        if (document == null)
            return NotFound();

        // Öğrenci sadece kendi belgesini görebilir, admin hepsini.
        if (!_currentUser.IsAdmin && document.StudentId != _currentUser.UserId)
            return NotFound();

        // Veri seti karşılaştırma sonuçları öğrenciden gizlenir, adminde gösterilir.
        var results = document.Results
            .Where(r => _currentUser.IsAdmin || r.RuleName != "Veri seti karşılaştırma")
            .ToList();

        var selection = await _db.InternshipDaySelections
            .FirstOrDefaultAsync(s => s.DocumentId == document.Id);

        var model = new ReportViewModel
        {
            DocumentId = document.Id,
            FileType = document.FileType,
            UploadedAt = document.UploadedAt,
            Status = document.Status,
            Errors = results.Where(r => !r.IsValid && r.Severity == Severity.Error).ToList(),
            Warnings = results.Where(r => !r.IsValid && r.Severity == Severity.Warning).ToList(),
            Passed = results.Where(r => r.IsValid).ToList(),
            SelectionWeekDays = selection?.WeekDays,
            SelectionStart = selection?.RangeStart,
            SelectionEnd = selection?.RangeEnd,
            CalculatedDays = selection?.CalculatedDays,
            FormInternshipDays = document.EnteredData?.InternshipDays
        };

        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> GoogleForm(int id)
    {
        var document = await _db.Documents.FirstOrDefaultAsync(d => d.Id == id);
        if (document == null || document.StudentId != _currentUser.UserId)
            return NotFound();

        return View(BuildGoogleFormModel(document));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> GoogleForm(GoogleFormViewModel model)
    {
        var document = await _db.Documents.FirstOrDefaultAsync(d => d.Id == model.DocumentId);
        if (document == null || document.StudentId != _currentUser.UserId)
            return NotFound();

        var url = model.Url?.Trim();
        var ok = Uri.TryCreate(url, UriKind.Absolute, out var uri)
                 && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
                 && (uri.Host == "docs.google.com" || uri.Host == "forms.gle");

        if (!ok)
        {
            var invalid = BuildGoogleFormModel(document);
            invalid.Url = model.Url;
            invalid.Error = "Geçersiz adres. Lütfen bir Google Form bağlantısı girin (docs.google.com veya forms.gle).";
            return View(invalid);
        }

        // Tamamlandı kilidi bunu engellemez: adres belgenin içeriği değil, teslim bilgisidir.
        if (document.GoogleFormUrl != url)
        {
            document.GoogleFormUrl = url;
            document.GoogleFormSubmittedAt = null;
            document.GoogleFormError = null;
            await _db.SaveChangesAsync();
        }

        // Belge zaten Tamamlandı ise bilgiler hemen gönderilir.
        await _googleForm.TrySubmitAsync(document);

        var result = BuildGoogleFormModel(document);
        result.Valid = true;
        return View(result);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SendGoogleForm(int id)
    {
        var document = await _db.Documents.FirstOrDefaultAsync(d => d.Id == id);
        if (document == null || document.StudentId != _currentUser.UserId)
            return NotFound();

        document.GoogleFormError = null;
        await _googleForm.TrySubmitAsync(document);

        return RedirectToAction("GoogleForm", new { id });
    }

    private static GoogleFormViewModel BuildGoogleFormModel(Document document) => new()
    {
        DocumentId = document.Id,
        Url = document.GoogleFormUrl,
        SubmittedAt = document.GoogleFormSubmittedAt,
        SubmitError = document.GoogleFormError,
        IsCompleted = document.Status == DocumentStatus.Tamamlandi
    };

    [HttpGet]
    public async Task<IActionResult> InternshipDays(int id)
    {
        var document = await _db.Documents.FirstOrDefaultAsync(d => d.Id == id);
        if (document == null || document.StudentId != _currentUser.UserId)
            return NotFound();

        var model = new InternshipDaysViewModel { DocumentId = id };

        var existing = await _db.InternshipDaySelections.FirstOrDefaultAsync(s => s.DocumentId == id);
        if (existing != null)
        {
            model.SelectedDays = existing.WeekDays
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .ToList();
            model.RangeStart = existing.RangeStart;
            model.RangeEnd = existing.RangeEnd;
        }

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> InternshipDays(InternshipDaysViewModel model)
    {
        var document = await _db.Documents.FirstOrDefaultAsync(d => d.Id == model.DocumentId);
        if (document == null || document.StudentId != _currentUser.UserId)
            return NotFound();

        // Tamamlandı kilidi: öğrenci değiştiremez.
        if (document.Status == DocumentStatus.Tamamlandi)
        {
            model.Error = "Bu belge tamamlandı, değiştirilemez.";
            return View(model);
        }

        var input = new InternshipDayInput
        {
            Days = model.SelectedDays,
            Start = model.RangeStart,
            End = model.RangeEnd
        };

        var error = input.IsEmpty ? "En az bir gün seçmeli ve tarihleri girmelisiniz." : input.Validate();
        if (error != null)
        {
            model.Error = error;
            return View(model);
        }

        var selection = await _db.InternshipDaySelections.FirstOrDefaultAsync(s => s.DocumentId == model.DocumentId);
        if (selection == null)
        {
            selection = new InternshipDaySelection { DocumentId = model.DocumentId };
            _db.InternshipDaySelections.Add(selection);
        }

        selection.WeekDays = input.WeekDaysString;
        selection.RangeStart = input.Start!.Value;
        selection.RangeEnd = input.End!.Value;
        selection.CalculatedDays = _calculator.Calculate(selection.WeekDays, selection.RangeStart, selection.RangeEnd);

        await _db.SaveChangesAsync();

        model.SelectedDays = input.Days.Where(InternshipDayInput.ValidDays.Contains).Distinct().ToList();
        model.Saved = true;
        return View(model);
    }
}