using StajSistemi.Helpers;
using Xunit;

namespace StajSistemi.Tests;

public class PhoneNormalizerTests
{
    [Theory]
    [InlineData("5321112233")]
    [InlineData("05321112233")]
    [InlineData("905321112233")]
    [InlineData("+90 532 111 22 33")]
    [InlineData("+90 (532) 111-22-33")]
    public void Farkli_yazimlar_ayni_standart_bicime_cevrilir(string input)
    {
        var ok = PhoneNormalizer.TryNormalize(input, out var normalized);

        Assert.True(ok);
        Assert.Equal("+90 532 111 22 33", normalized);
    }

    [Theory]
    [InlineData("12345")]            // çok kısa
    [InlineData("532111223344")]     // çok uzun
    [InlineData("abc")]              // rakam yok
    [InlineData("")]
    [InlineData(null)]
    public void Gecersiz_telefon_false_doner(string? input)
    {
        var ok = PhoneNormalizer.TryNormalize(input, out var normalized);

        Assert.False(ok);
        Assert.Equal("", normalized);
    }
}
