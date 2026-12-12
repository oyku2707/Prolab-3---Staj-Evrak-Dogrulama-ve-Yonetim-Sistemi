using System.Globalization;
using System.Text.RegularExpressions;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using Microsoft.EntityFrameworkCore;
using StajSistemi.Data;
using StajSistemi.Domain.Entities;
using StajSistemi.Domain.Enums;

namespace StajSistemi.Services.Documents;

// Ek-17 (staj başvuru listesi) şablonunu Tamamlandı belgelerin bilgileriyle doldurur.
// Şablon: Templates/Ek17.xlsx, sayfa adı "Ek17 Formu", veri satırları 6-22 (en fazla 17 öğrenci).
public class Ek17Service : IEk17Service
{
    private const string SheetName = "Ek17 Formu";
    private const int FirstRow = 6;
    private const int MaxRows = 17;
    private static readonly CultureInfo Tr = new("tr-TR");

    private readonly AppDbContext _db;
    private readonly IWebHostEnvironment _env;

    public Ek17Service(AppDbContext db, IWebHostEnvironment env)
    {
        _db = db;
        _env = env;
    }

    public async Task<Ek17Result> GenerateAsync(IReadOnlyCollection<int> documentIds, string preparedBy)
    {
        if (documentIds == null || documentIds.Count == 0)
            return Fail("Lütfen en az bir belge seçin.");
        if (documentIds.Count > MaxRows)
            return Fail($"Ek-17 en fazla {MaxRows} öğrenci içerebilir. Seçimi azaltın.");

        var documents = await _db.Documents
            .Where(d => documentIds.Contains(d.Id))
            .OrderBy(d => d.Id)
            .ToListAsync();

        if (documents.Count != documentIds.Distinct().Count())
            return Fail("Seçilen belgelerden bazıları bulunamadı.");
        if (documents.Any(d => d.Status != DocumentStatus.Tamamlandi))
            return Fail("Ek-17 yalnızca Tamamlandı statüsündeki belgelerden oluşturulabilir.");

        var templatePath = Path.Combine(_env.ContentRootPath, "Templates", "Ek17.xlsx");
        if (!File.Exists(templatePath))
            return Fail("Ek-17 şablonu bulunamadı (Templates/Ek17.xlsx).");

        var bytes = await File.ReadAllBytesAsync(templatePath);
        var stream = new MemoryStream();
        await stream.WriteAsync(bytes);
        stream.Position = 0;

        using (var spreadsheet = SpreadsheetDocument.Open(stream, true))
        {
            var workbookPart = spreadsheet.WorkbookPart
                ?? throw new InvalidOperationException("Şablon bozuk: çalışma kitabı yok.");
            var workbook = workbookPart.Workbook
                ?? throw new InvalidOperationException("Şablon bozuk: çalışma kitabı içeriği yok.");
            var sheet = workbook.Descendants<Sheet>().FirstOrDefault(s => s.Name == SheetName)
                ?? throw new InvalidOperationException($"Şablonda '{SheetName}' sayfası yok.");
            var worksheetPart = (WorksheetPart)workbookPart.GetPartById(sheet.Id!);
            var worksheet = worksheetPart.Worksheet
                ?? throw new InvalidOperationException("Şablon bozuk: sayfa içeriği yok.");
            var data = worksheet.GetFirstChild<SheetData>()
                ?? throw new InvalidOperationException("Şablon bozuk: sayfa verisi yok.");

            FillHeader(data, documents);

            for (var i = 0; i < documents.Count; i++)
                FillRow(data, FirstRow + i, documents[i]);

            SetText(data, "C27", "Tarih : " + DateTime.Now.ToString("dd.MM.yyyy"));
            SetText(data, "C29", "Adı-Soyadı: " + preparedBy);

            worksheet.Save();
        }

        return new Ek17Result
        {
            Success = true,
            Content = stream.ToArray(),
            FileName = $"Ek17_{DateTime.Now:yyyyMMdd_HHmm}.xlsx"
        };
    }

    // ---- Başlık: bölüm ve öğretim yılı ----
    private static void FillHeader(SheetData data, List<Document> documents)
    {
        var entries = documents.Select(d => d.EnteredData ?? d.ExtractedData).Where(e => e != null).ToList();

        var department = entries
            .Select(e => (e!.Department ?? "").Trim())
            .Where(s => s.Length > 0)
            .GroupBy(s => s, StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(g => g.Count())
            .Select(g => g.Key)
            .FirstOrDefault();
        if (department != null)
            SetText(data, "B2", $"KOCAELİ ÜNİVERSİTESİ {department.ToUpper(Tr)} BÖLÜMÜ");

        var year = entries
            .Select(e => Regex.Match(e!.AcademicYear ?? "", @"\d{4}-\d{4}"))
            .Where(m => m.Success)
            .Select(m => m.Value)
            .FirstOrDefault();
        if (year != null)
            SetText(data, "B3", $"{year}   EĞİTİM ÖĞRETİM DÖNEMİ STAJ BAŞVURU LİSTESİ");
    }

    // ---- Bir öğrenci satırı ----
    private static void FillRow(SheetData data, int row, Document document)
    {
        var e = document.EnteredData ?? document.ExtractedData ?? new Ek16Data();

        SplitName(e.StudentFullName, out var firstName, out var lastName);

        var tc = (e.TcNo ?? "").Trim();
        if (e.Nationality == Nationality.Yabanci)
            tc += "\nYabancı Uyruklu";

        SetText(data, $"C{row}", firstName);
        SetText(data, $"D{row}", lastName);
        SetText(data, $"E{row}", tc);
        SetText(data, $"F{row}", FormatDate(e.BirthDate));
        // G sütunu şablonda tarih biçimli olduğu için sayı metin olarak yazılır (### görünmesin).
        SetText(data, $"G{row}", e.HealthAidStatus?.ToString() ?? "");
        SetText(data, $"H{row}", FormatDate(e.StartDate));
        SetText(data, $"I{row}", FormatDate(e.EndDate));
        if (e.InternshipDays != null)
            SetNumber(data, $"J{row}", e.InternshipDays.Value);
        // K: "Devam Etmediği Günler" sistemde tutulmadığı için boş bırakılır.
        SetText(data, $"L{row}", e.IsAbroad == null ? "" : (e.IsAbroad.Value ? "E" : "H"));
        SetText(data, $"M{row}", JoinCompany(e.CompanyName, e.CompanyAddress));
    }

    private static void SplitName(string? fullName, out string firstName, out string lastName)
    {
        var parts = (fullName ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 0) { firstName = ""; lastName = ""; return; }
        if (parts.Length == 1) { firstName = parts[0]; lastName = ""; return; }
        lastName = parts[^1];
        firstName = string.Join(' ', parts[..^1]);
    }

    private static string JoinCompany(string? name, string? address)
    {
        name = (name ?? "").Trim();
        address = (address ?? "").Trim();
        if (name.Length > 0 && address.Length > 0) return $"{name} - {address}";
        return name.Length > 0 ? name : address;
    }

    private static string FormatDate(DateTime? date) => date?.ToString("dd.MM.yyyy") ?? "";

    // ---- Hücre yardımcıları (şablondaki hücreler ve stilleri zaten var, yalnızca değer yazılır) ----
    private static Cell GetCell(SheetData data, string reference)
    {
        var rowIndex = uint.Parse(new string(reference.Where(char.IsDigit).ToArray()));
        var row = data.Elements<Row>().FirstOrDefault(r => r.RowIndex?.Value == rowIndex)
            ?? throw new InvalidOperationException($"Şablonda {rowIndex}. satır yok.");
        return row.Elements<Cell>().FirstOrDefault(c => c.CellReference?.Value == reference)
            ?? throw new InvalidOperationException($"Şablonda {reference} hücresi yok.");
    }

    private static void SetText(SheetData data, string reference, string text)
    {
        var cell = GetCell(data, reference);
        cell.RemoveAllChildren();
        cell.DataType = CellValues.InlineString;
        cell.InlineString = new InlineString(new Text(text) { Space = SpaceProcessingModeValues.Preserve });
    }

    private static void SetNumber(SheetData data, string reference, int value)
    {
        var cell = GetCell(data, reference);
        cell.RemoveAllChildren();
        cell.DataType = CellValues.Number;
        cell.CellValue = new CellValue(value.ToString(CultureInfo.InvariantCulture));
    }

    private static Ek17Result Fail(string error) => new() { Success = false, Error = error };
}