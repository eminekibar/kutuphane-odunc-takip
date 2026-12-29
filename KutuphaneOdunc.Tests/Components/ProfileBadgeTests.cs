using Bunit;
using KutuphaneOdunc.Components.Shared;

namespace KutuphaneOdunc.Tests.Components;

public class ProfileBadgeTests : BunitContext
{
    [Theory]
    [InlineData("Ayşe Yılmaz", "AY")]
    [InlineData("ilker özgür", "İÖ")]
    public void Bas_harfler_ve_ad_soyad_gorunmeli(string adSoyad, string harfler)
    {
        var cut = Render<ProfileBadge>(p => p.Add(x => x.FullName, adSoyad));

        Assert.Equal(harfler, cut.Find(".avatar").TextContent);
        Assert.Equal(adSoyad, cut.Find(".user-name").TextContent);
    }

    [Fact]
    public void Avatar_ekran_okuyucudan_gizlenmeli()
    {
        var cut = Render<ProfileBadge>(p => p.Add(x => x.FullName, "Ayşe Yılmaz"));

        Assert.Equal("true", cut.Find(".avatar").GetAttribute("aria-hidden"));
        Assert.Equal("Giriş yapan: ", cut.Find(".visually-hidden").TextContent);
    }
}
