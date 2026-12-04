namespace StajSistemi.Services.Documents;

// Yükleme formundan gelen haftalık staj günleri ve tarih aralığı (isteğe bağlı).
public class InternshipDayInput
{
    public static readonly string[] ValidDays =
        { "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday" };

    public List<string> Days { get; set; } = new();
    public DateTime? Start { get; set; }
    public DateTime? End { get; set; }

    public bool IsEmpty => Days.Count == 0 && Start == null && End == null;

    // Sözleşme biçimi: "Monday,Tuesday" (haftanın sırasıyla, tekrarsız).
    public string WeekDaysString => string.Join(",", ValidDays.Where(Days.Contains));

    public string? Validate()
    {
        if (IsEmpty) return null; // günler isteğe bağlı
        if (Days.Any(d => !ValidDays.Contains(d))) return "Geçersiz gün seçimi.";
        if (Days.Count == 0) return "Staj günü girdiyseniz en az bir gün işaretleyin.";
        if (Start == null || End == null) return "Staj başlangıç ve bitiş tarihini girin.";
        if (End < Start) return "Staj bitiş tarihi başlangıç tarihinden önce olamaz.";
        return null;
    }
}