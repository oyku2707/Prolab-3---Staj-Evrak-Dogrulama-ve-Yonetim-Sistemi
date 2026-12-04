using StajSistemi.Domain.Entities;
using StajSistemi.Domain.Enums;

namespace StajSistemi.Models;

public class ReportViewModel
{
    public int DocumentId { get; set; }
    public string FileType { get; set; } = "";
    public DateTime UploadedAt { get; set; }
    public DocumentStatus Status { get; set; }

    public List<ValidationResultRecord> Errors { get; set; } = new();
    public List<ValidationResultRecord> Warnings { get; set; } = new();
    public List<ValidationResultRecord> Passed { get; set; } = new();
    // Staj günü bilgisi (seçim yapılmışsa dolu)
    public string? SelectionWeekDays { get; set; }
    public DateTime? SelectionStart { get; set; }
    public DateTime? SelectionEnd { get; set; }
    public int? CalculatedDays { get; set; }
    public int? FormInternshipDays { get; set; }
}