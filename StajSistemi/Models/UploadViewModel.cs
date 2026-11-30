using StajSistemi.Domain.Entities;

namespace StajSistemi.Models;

public class UploadViewModel
{
    public int? DocumentId { get; set; }
    public IFormFile? File { get; set; }
    public Ek16Data Entered { get; set; } = new();

    // Haftalık staj günleri (İngilizce gün adları) ve tarih aralığı, isteğe bağlı.
    public List<string> SelectedDays { get; set; } = new();
    public DateTime? RangeStart { get; set; }
    public DateTime? RangeEnd { get; set; }
}