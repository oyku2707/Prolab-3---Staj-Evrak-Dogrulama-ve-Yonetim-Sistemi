using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StajSistemi.Data;
using StajSistemi.Domain.Enums;
using StajSistemi.Helpers;

namespace StajSistemi.Controllers;

// Admin için filtreye uyan belgelerin raporunu Excel (.xlsx) olarak üretir
// (proje dokümanı 4.2: rapor oluşturabilir).
[Authorize(Roles = "ROLE_ADMIN")]
public class ReportsController : Controller
{
    private static readonly string[] Headers =
    {
        "Belge No", "Öğrenci No", "Ad Soyad", "Biçim", "Statü", "Yükleme Tarihi",
        "Hata", "Uyarı", "Başarısız Kurallar", "Google Form Gönderildi"
    };

    private static readonly double[] Widths = { 10, 14, 24, 9, 14, 18, 8, 8, 50, 22 };

    private readonly AppDbContext _db;

    public ReportsController(AppDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    public async Task<IActionResult> Excel(
        DocumentStatus? status, string? q, string? rule, DateTime? dateFrom, DateTime? dateTo)
    {
        var query = _db.Documents.Include(d => d.Results).AsQueryable();

        if (status != null)
            query = query.Where(d => d.Status == status);

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(d =>
                d.EnteredData!.StudentNo!.Contains(term) ||
                d.EnteredData.StudentFullName!.Contains(term));
        }

        if (!string.IsNullOrWhiteSpace(rule))
            query = query.Where(d => d.Results.Any(r => !r.IsValid && r.RuleName == rule));

        if (dateFrom != null)
        {
            var from = dateFrom.Value.Date;
            query = query.Where(d => d.UploadedAt >= from);
        }
        if (dateTo != null)
        {
            var until = dateTo.Value.Date.AddDays(1);
            query = query.Where(d => d.UploadedAt < until);
        }

        var documents = await query.OrderByDescending(d => d.UploadedAt).ToListAsync();

        // Her satır: sayılar int, diğerleri metin.
        var rows = new List<object[]>();
        foreach (var d in documents)
        {
            var failed = d.Results.Where(r => !r.IsValid).ToList();
            rows.Add(new object[]
            {
                d.Id,
                d.EnteredData?.StudentNo ?? "",
                d.EnteredData?.StudentFullName ?? "",
                d.FileType,
                StatusDisplay.Label(d.Status),
                d.UploadedAt.ToString("dd.MM.yyyy HH:mm"),
                failed.Count(r => r.Severity == Severity.Error),
                failed.Count(r => r.Severity == Severity.Warning),
                string.Join(" | ", failed.Select(r => r.RuleName).Distinct()),
                d.GoogleFormSubmittedAt != null
                    ? d.GoogleFormSubmittedAt.Value.ToString("dd.MM.yyyy HH:mm")
                    : "Hayır"
            });
        }

        var bytes = BuildWorkbook(rows);
        return File(bytes,
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"Rapor_{DateTime.Now:yyyyMMdd_HHmm}.xlsx");
    }

    private static byte[] BuildWorkbook(List<object[]> rows)
    {
        using var stream = new MemoryStream();
        using (var document = SpreadsheetDocument.Create(stream, SpreadsheetDocumentType.Workbook))
        {
            var workbookPart = document.AddWorkbookPart();
            workbookPart.Workbook = new Workbook();

            // Stiller: 0 normal, 1 kalın başlık
            var stylesPart = workbookPart.AddNewPart<WorkbookStylesPart>();
            stylesPart.Stylesheet = new Stylesheet(
                new Fonts(
                    new Font(new FontSize { Val = 11 }, new FontName { Val = "Calibri" }),
                    new Font(new Bold(), new FontSize { Val = 11 }, new FontName { Val = "Calibri" })),
                new Fills(
                    new Fill(new PatternFill { PatternType = PatternValues.None }),
                    new Fill(new PatternFill { PatternType = PatternValues.Gray125 })),
                new Borders(new Border()),
                new CellStyleFormats(new CellFormat()),
                new CellFormats(
                    new CellFormat(),
                    new CellFormat { FontId = 1, ApplyFont = true }));
            stylesPart.Stylesheet.Save();

            var sheetData = new SheetData();

            var header = new Row { RowIndex = 1 };
            for (var c = 0; c < Headers.Length; c++)
            {
                var cell = TextCell(c, 1, Headers[c]);
                cell.StyleIndex = 1;
                header.Append(cell);
            }
            sheetData.Append(header);

            for (var r = 0; r < rows.Count; r++)
            {
                var rowIndex = (uint)(r + 2);
                var row = new Row { RowIndex = rowIndex };
                for (var c = 0; c < rows[r].Length; c++)
                {
                    row.Append(rows[r][c] is int number
                        ? NumberCell(c, rowIndex, number)
                        : TextCell(c, rowIndex, rows[r][c]?.ToString() ?? ""));
                }
                sheetData.Append(row);
            }

            var columns = new Columns();
            for (var c = 0; c < Widths.Length; c++)
                columns.Append(new Column { Min = (uint)(c + 1), Max = (uint)(c + 1), Width = Widths[c], CustomWidth = true });

            var worksheetPart = workbookPart.AddNewPart<WorksheetPart>();
            worksheetPart.Worksheet = new Worksheet(columns, sheetData);
            worksheetPart.Worksheet.Save();

            workbookPart.Workbook.AppendChild(new Sheets(new Sheet
            {
                Id = workbookPart.GetIdOfPart(worksheetPart),
                SheetId = 1,
                Name = "Rapor"
            }));
            workbookPart.Workbook.Save();
        }

        return stream.ToArray();
    }

    private static string Reference(int column, uint row) => ((char)('A' + column)).ToString() + row;

    private static DocumentFormat.OpenXml.Spreadsheet.Cell TextCell(int column, uint row, string text) => new()
    {
        CellReference = Reference(column, row),
        DataType = CellValues.InlineString,
        InlineString = new InlineString(new Text(text) { Space = SpaceProcessingModeValues.Preserve })
    };

    private static DocumentFormat.OpenXml.Spreadsheet.Cell NumberCell(int column, uint row, int value) => new()
    {
        CellReference = Reference(column, row),
        DataType = CellValues.Number,
        CellValue = new CellValue(value.ToString(System.Globalization.CultureInfo.InvariantCulture))
    };
}