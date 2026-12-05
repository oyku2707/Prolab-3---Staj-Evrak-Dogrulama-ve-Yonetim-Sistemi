using System.Globalization;
using StajSistemi.Domain.Enums;

namespace StajSistemi.Validation.Rules;

public class InternshipDaysRule : ValidationRuleBase
{
    // Haftanın sırasıyla Türkçe gün adları (mesajlarda öğrencinin seçtiği günleri göstermek için).
    private static readonly (DayOfWeek Day, string Name)[] DayNames =
    {
        (DayOfWeek.Monday, "Pazartesi"),
        (DayOfWeek.Tuesday, "Salı"),
        (DayOfWeek.Wednesday, "Çarşamba"),
        (DayOfWeek.Thursday, "Perşembe"),
        (DayOfWeek.Friday, "Cuma"),
        (DayOfWeek.Saturday, "Cumartesi"),
        (DayOfWeek.Sunday, "Pazar"),
    };

    public override string Name => "Staj günü";

    public override IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        // Öğrenci formda gün seçmediyse karşılaştırılacak bir şey yoktur. Alan formda isteğe bağlı
        // olduğu için bu bir hata değil, uyarıdır.
        if (context.CalculatedDays is null || context.SelectedRangeStart is null || context.SelectedRangeEnd is null)
        {
            return
            [
                Fail("InternshipDays",
                    "Staj günleri seçilmediği için belgedeki gün sayısı ve tarihler seçimle karşılaştırılamadı.",
                    Severity.Warning,
                    "Yükleme formunda haftalık staj günlerinizi ve tarih aralığını seçerseniz gün sayısı da otomatik doğrulanır.")
            ];
        }

        var data = context.Data;
        var rangeStart = context.SelectedRangeStart.Value;
        var rangeEnd = context.SelectedRangeEnd.Value;

        var results = new List<ValidationResult>();

        // Belgede gün sayısı ya da tarih okunamadıysa o kontrol atlanır; eksik alanı başka kurallar yakalar.
        if (data.InternshipDays is not null)
            results.Add(CheckDayCount(data.InternshipDays.Value, context.CalculatedDays.Value,
                context.SelectedWeekDays, rangeStart, rangeEnd));

        var dates = CheckDatesInRange(data.StartDate, data.EndDate, rangeStart, rangeEnd);
        if (dates is not null)
            results.Add(dates);

        var weekend = CheckWeekend(data.WorksOnWeekends, context.SelectedWeekDays);
        if (weekend is not null)
            results.Add(weekend);

        return results;
    }

    // Belgedeki gün sayısı, öğrencinin seçtiği günler ve tarih aralığından (resmi tatiller düşülerek)
    // hesaplanan sayıyla birebir aynı olmalıdır.
    private ValidationResult CheckDayCount(int documentDays, int calculatedDays,
        List<DayOfWeek> weekDays, DateTime rangeStart, DateTime rangeEnd)
    {
        if (documentDays == calculatedDays)
            return Pass("InternshipDays");

        return Fail("InternshipDays",
            $"Belgede staj gün sayısı {documentDays} yazıyor, ancak seçtiğiniz günlere ({FormatDays(weekDays)}) ve " +
            $"{FormatDate(rangeStart)} - {FormatDate(rangeEnd)} tarih aralığına göre, resmi tatiller düşülünce {calculatedDays} gün çıkıyor.",
            suggestion: "Belgedeki gün sayısını bu hesapla uyumlu hale getirin ya da formdaki gün ve tarih seçiminizi kontrol edin.");
    }

    // Belgedeki başlangıç ve bitiş tarihleri, öğrencinin seçtiği aralığın içinde olmalıdır.
    // (Aralık gereğinden genişse gün sayısı zaten tutmaz ve CheckDayCount yakalar.)
    private ValidationResult? CheckDatesInRange(DateTime? documentStart, DateTime? documentEnd,
        DateTime rangeStart, DateTime rangeEnd)
    {
        if (documentStart is null && documentEnd is null)
            return null;

        var outside = new List<string>();
        if (documentStart is not null && !IsInRange(documentStart.Value, rangeStart, rangeEnd))
            outside.Add($"başlangıç tarihi ({FormatDate(documentStart.Value)})");
        if (documentEnd is not null && !IsInRange(documentEnd.Value, rangeStart, rangeEnd))
            outside.Add($"bitiş tarihi ({FormatDate(documentEnd.Value)})");

        if (outside.Count == 0)
            return Pass("InternshipDates");

        return Fail("InternshipDates",
            $"Belgedeki staj {string.Join(" ve ", outside)}, seçtiğiniz tarih aralığının " +
            $"({FormatDate(rangeStart)} - {FormatDate(rangeEnd)}) dışında kalıyor.",
            suggestion: "Formdaki tarih aralığı ile belgedeki staj tarihlerinin aynı dönemi gösterdiğinden emin olun.");
    }

    // Belgede "Hafta sonu çalışılıyor mu: Hayır" yazıyorsa Cumartesi ya da Pazar seçilmemelidir.
    // Bu kontrol şartnamede açıkça yazmadığı için hata değil, uyarıdır.
    private ValidationResult? CheckWeekend(bool? worksOnWeekends, List<DayOfWeek> weekDays)
    {
        if (worksOnWeekends != false)
            return null;

        var weekendDays = weekDays
            .Where(d => d is DayOfWeek.Saturday or DayOfWeek.Sunday)
            .ToList();

        if (weekendDays.Count == 0)
            return Pass("WorksOnWeekends");

        return Fail("WorksOnWeekends",
            $"Hafta sonu günü ({FormatDays(weekendDays)}) seçtiniz, ancak belgede 'Hafta sonu çalışılıyor mu' alanı Hayır olarak işaretli.",
            Severity.Warning,
            "Belgedeki hafta sonu bilgisini ya da seçtiğiniz günleri kontrol edin.");
    }

    private static bool IsInRange(DateTime date, DateTime rangeStart, DateTime rangeEnd) =>
        date.Date >= rangeStart.Date && date.Date <= rangeEnd.Date;

    private static string FormatDays(IEnumerable<DayOfWeek> days)
    {
        var set = days.ToHashSet();
        return string.Join(", ", DayNames.Where(d => set.Contains(d.Day)).Select(d => d.Name));
    }

    private static string FormatDate(DateTime date) =>
        date.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);
}
