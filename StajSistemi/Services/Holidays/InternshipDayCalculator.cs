using StajSistemi.Domain.Interfaces;

namespace StajSistemi.Services.Holidays;

/// <summary>
/// Staj gün sayısını hesaplar: seçilen hafta günlerinin tarih aralığındaki sayısından
/// (başlangıç ve bitiş dahil) resmi tatillere denk gelenleri düşer.
/// </summary>
public class InternshipDayCalculator : IInternshipDayCalculator
{
    private readonly IHolidayProvider _holidays;

    public InternshipDayCalculator(IHolidayProvider holidays)
    {
        _holidays = holidays;
    }

    public int Calculate(string weekDays, DateTime start, DateTime end)
    {
        var from = start.Date;
        var to = end.Date;
        if (to < from) return 0;

        // "Monday,Tuesday" -> {Monday, Tuesday}; tanınmayan adlar yok sayılır
        var selected = new HashSet<DayOfWeek>();
        foreach (var name in (weekDays ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (Enum.TryParse<DayOfWeek>(name, ignoreCase: true, out var day) && Enum.IsDefined(day))
                selected.Add(day);
        }
        if (selected.Count == 0) return 0;

        var holidays = _holidays.GetHolidays(from, to).Select(h => h.Date).ToHashSet();

        var count = 0;
        for (var d = from; d <= to; d = d.AddDays(1))
        {
            if (selected.Contains(d.DayOfWeek) && !holidays.Contains(d))
                count++;
        }
        return count;
    }
}