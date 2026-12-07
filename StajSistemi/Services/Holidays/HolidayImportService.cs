using System.Globalization;
using Microsoft.EntityFrameworkCore;
using StajSistemi.Data;
using StajSistemi.Domain.Entities;
using StajSistemi.DTOs;
using StajSistemi.Services.Dataset;

namespace StajSistemi.Services.Holidays;

/// <summary>
/// Admin'in yüklediği CSV'den resmi tatilleri içe aktarır (sütunlar: Date, Name).
/// Aynı tarih zaten varsa adı güncellenir, yoksa eklenir.
/// </summary>
public class HolidayImportService
{
    private static readonly string[] DateFormats = { "dd.MM.yyyy", "yyyy-MM-dd" };

    private readonly AppDbContext _context;
    private readonly IEnumerable<IDatasetReader> _readers;

    public HolidayImportService(AppDbContext context, IEnumerable<IDatasetReader> readers)
    {
        _context = context;
        _readers = readers;
    }

    public async Task<DatasetImportResult> ImportAsync(Stream stream, string extension)
    {
        var result = new DatasetImportResult();

        var reader = _readers.FirstOrDefault(r => r.Supports(extension));
        if (reader == null)
        {
            result.Error = "Desteklenmeyen dosya türü. Şu an sadece .csv kabul edilir.";
            return result;
        }

        // Tablodaki mevcut tatiller tarihe göre aranır
        var existing = (await _context.Holidays.ToListAsync())
            .GroupBy(h => h.Date.Date)
            .ToDictionary(g => g.Key, g => g.First());
        var seenDates = new HashSet<DateTime>();

        foreach (var row in reader.Read(stream))
        {
            var f = row.Fields;

            if (f.Length < 2)
            { Reject(result, row, $"Eksik sütun (Date ve Name bekleniyor, {f.Length} var)."); continue; }

            if (!DateTime.TryParseExact(f[0], DateFormats, CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out DateTime date))
            { Reject(result, row, $"Tarih geçersiz: '{f[0]}' (gg.aa.yyyy bekleniyor)."); continue; }

            string name = f[1].Trim();
            if (name == "")
            { Reject(result, row, "Tatil adı boş."); continue; }

            date = date.Date;
            if (!seenDates.Add(date))
            { Reject(result, row, $"Aynı tarih dosyada birden fazla kez var: {date:dd.MM.yyyy}."); continue; }

            if (existing.TryGetValue(date, out var holiday))
            {
                holiday.Name = name;
                result.Updated++;
            }
            else
            {
                _context.Holidays.Add(new Holiday { Date = date, Name = name });
                result.Added++;
            }
        }

        await _context.SaveChangesAsync();
        return result;
    }

    private static void Reject(DatasetImportResult result, DatasetRow row, string reason) =>
        result.Rejected.Add(new RejectedRow { LineNumber = row.LineNumber, Reason = reason });
}