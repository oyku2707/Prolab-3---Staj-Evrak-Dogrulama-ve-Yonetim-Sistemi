using StajSistemi.Domain.Enums;
using StajSistemi.Helpers;
using Xunit;

namespace StajSistemi.Tests;

public class TcKimlikCheckerTests
{
    [Theory]
    [InlineData("28473910206")] // students.csv'deki geçerli numaralar
    [InlineData("51928473032")]
    [InlineData("14920384720")]
    public void Gecerli_TC_numarasi_null_doner(string tc)
    {
        Assert.Null(TcKimlikChecker.Validate(tc, Nationality.TC));
    }

    [Fact]
    public void Kontrol_hanesi_yanlissa_hata_doner()
    {
        // 28473910206'nın son hanesi bozuldu
        var error = TcKimlikChecker.Validate("28473910284", Nationality.TC);
        Assert.NotNull(error);
    }

    [Theory]
    [InlineData("1234567890")]     // 10 hane
    [InlineData("123456789012")]   // 12 hane
    [InlineData("2847391020a")]    // rakam olmayan karakter
    [InlineData("")]               // boş
    public void Hane_sayisi_veya_karakter_yanlissa_hata_doner(string tc)
    {
        Assert.NotNull(TcKimlikChecker.Validate(tc, Nationality.TC));
    }

    [Fact]
    public void TC_uyruklu_icin_ilk_hane_sifir_olamaz()
    {
        var error = TcKimlikChecker.Validate("02847391020", Nationality.TC);
        Assert.NotNull(error);
        Assert.Contains("0", error);
    }

    [Fact]
    public void Yabanci_uyruklu_icin_99_ile_baslayan_numara_gecerli()
    {
        Assert.Null(TcKimlikChecker.Validate("99123456789", Nationality.Yabanci));
    }

    [Fact]
    public void Yabanci_uyruklu_icin_99_ile_baslamayan_numara_hata_doner()
    {
        Assert.NotNull(TcKimlikChecker.Validate("12345678901", Nationality.Yabanci));
    }
}
