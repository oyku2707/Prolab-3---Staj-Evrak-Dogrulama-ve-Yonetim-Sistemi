using StajSistemi.Domain.Interfaces;
using StajSistemi.Services.Holidays;
using Xunit;

namespace StajSistemi.Tests;

public class InternshipDayCalculatorTests
{
    // Veritabanına gitmeyen sahte tatil sağlayıcı: verilen tarihlerden aralığa düşenleri döner
    private class FakeHolidayProvider : IHolidayProvider
    {
        private readonly DateTime[] _holidays;
        public FakeHolidayProvider(params DateTime[] holidays) => _holidays = holidays;

        public IReadOnlyList<DateTime> GetHolidays(DateTime start, DateTime end) =>
            _holidays.Where(h => h.Date >= start.Date && h.Date <= end.Date)
                     .OrderBy(h => h).ToList();
    }

    private static InternshipDayCalculator Create(params DateTime[] holidays) =>
        new(new FakeHolidayProvider(holidays));

    [Fact]
    public void Haziran_2026_pazartesi_sali_tatilsiz_10_gun()
    {
        // 2026 Haziran: 5 pazartesi (1, 8, 15, 22, 29) + 5 salı (2, 9, 16, 23, 30) = 10
        var calc = Create();

        var result = calc.Calculate("Monday,Tuesday", new DateTime(2026, 6, 1), new DateTime(2026, 6, 30));

        Assert.Equal(10, result);
    }

    [Fact]
    public void Secilen_gune_denk_gelen_tatil_dusulur()
    {
        // 1 Haziran 2026 pazartesi tatil kabul edildi
        var calc = Create(new DateTime(2026, 6, 1));

        var result = calc.Calculate("Monday,Tuesday", new DateTime(2026, 6, 1), new DateTime(2026, 6, 30));

        Assert.Equal(9, result);
    }

    [Fact]
    public void Secilmeyen_gune_denk_gelen_tatil_sonucu_degistirmez()
    {
        // 3 Haziran 2026 çarşamba, çarşamba seçili değil
        var calc = Create(new DateTime(2026, 6, 3));

        var result = calc.Calculate("Monday,Tuesday", new DateTime(2026, 6, 1), new DateTime(2026, 6, 30));

        Assert.Equal(10, result);
    }

    [Fact]
    public void Temmuz_2026_carsamba_15_Temmuz_tatili_dusulur()
    {
        // Temmuz 2026'da 5 çarşamba var (1, 8, 15, 22, 29); 15 Temmuz tatil
        var calc = Create(new DateTime(2026, 7, 15));

        var result = calc.Calculate("Wednesday", new DateTime(2026, 7, 1), new DateTime(2026, 7, 31));

        Assert.Equal(4, result);
    }

    [Fact]
    public void Baslangic_ve_bitis_tarihi_dahildir()
    {
        var calc = Create();

        // 1 Haziran 2026 pazartesi: aynı gün başlayıp biter
        Assert.Equal(1, calc.Calculate("Monday", new DateTime(2026, 6, 1), new DateTime(2026, 6, 1)));
        // Salı seçili değil
        Assert.Equal(0, calc.Calculate("Tuesday", new DateTime(2026, 6, 1), new DateTime(2026, 6, 1)));
    }

    [Fact]
    public void Bitis_baslangictan_once_ise_sifir_doner()
    {
        var calc = Create();

        var result = calc.Calculate("Monday", new DateTime(2026, 6, 30), new DateTime(2026, 6, 1));

        Assert.Equal(0, result);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Funday,Notaday")]
    public void Gecerli_gun_secilmediyse_sifir_doner(string days)
    {
        var calc = Create();

        Assert.Equal(0, calc.Calculate(days, new DateTime(2026, 6, 1), new DateTime(2026, 6, 30)));
    }

    [Fact]
    public void Gun_adlari_buyuk_kucuk_harf_ve_bosluk_duyarsizdir()
    {
        var calc = Create();

        var result = calc.Calculate("monday,  TUESDAY ", new DateTime(2026, 6, 1), new DateTime(2026, 6, 30));

        Assert.Equal(10, result);
    }

    [Fact]
    public void Tatil_saat_bilgisi_olsa_bile_tarih_olarak_eslesir()
    {
        var calc = Create(new DateTime(2026, 6, 1, 13, 45, 0));

        var result = calc.Calculate("Monday,Tuesday", new DateTime(2026, 6, 1), new DateTime(2026, 6, 30));

        Assert.Equal(9, result);
    }
}
