using StajSistemi.Domain.Entities;

namespace StajSistemi.Validation;

public class ValidationContext
{
    public Ek16Data Data { get; init; } = new();
    public Ek16Data? Entered { get; init; }
    public StudentProfile? Profile { get; init; }
    public List<DayOfWeek> SelectedWeekDays { get; init; } = new();

    // Öğrencinin yükleme formunda girdiği staj tarih aralığı ve resmi tatiller düşülerek
    // hesaplanmış gün sayısı. Öğrenci gün seçmediyse üçü de boş (null) kalır.
    public DateTime? SelectedRangeStart { get; init; }
    public DateTime? SelectedRangeEnd { get; init; }
    public int? CalculatedDays { get; init; }
    public DateTime SubmissionDate { get; init; }
}