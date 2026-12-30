using System.Globalization;
using KutuphaneOdunc.Models;

namespace KutuphaneOdunc.Tests.Models;

public class NameHelperTests
{
    [Theory]
    [InlineData("Ayşe", "A")]
    [InlineData("Ayşe Yılmaz", "AY")]
    [InlineData("Ali Can Demir", "AD")]
    [InlineData("ayşe yılmaz", "AY")]
    [InlineData("ilker ışık", "İI")]
    [InlineData("ırmak işık", "Iİ")]
    [InlineData("  Ayşe   Yılmaz  ", "AY")]
    [InlineData("", "")]
    public void Bas_harfler_dogru_hesaplanmali(string adSoyad, string beklenen)
    {
        Assert.Equal(beklenen, NameHelper.GetInitials(adSoyad));
    }

    [Fact]
    public void Bas_harfler_dil_ayarindan_bagimsiz_olmali()
    {
        // Sunucunun dili İngilizce olsa bile "i" → "İ" olmalı.
        var onceki = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("en-US");

            Assert.Equal("İÖ", NameHelper.GetInitials("ilker özgür"));
        }
        finally
        {
            CultureInfo.CurrentCulture = onceki;
        }
    }
}
