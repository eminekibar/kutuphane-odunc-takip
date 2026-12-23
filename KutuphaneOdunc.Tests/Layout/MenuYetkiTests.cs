using System.Security.Claims;
using Bunit;
using Bunit.TestDoubles;
using KutuphaneOdunc.Components.Layout;
using KutuphaneOdunc.Models;
using KutuphaneOdunc.Services;
using KutuphaneOdunc.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;

namespace KutuphaneOdunc.Tests.Layout;

// Menü role göre değişiyor (#80): giriş yapmamış kullanıcı, üye ve görevli farklı linkler görüyor.
public class MenuYetkiTests : BunitContext
{
    private readonly BunitAuthorizationContext _auth;

    public MenuYetkiTests()
    {
        Services.AddSingleton<ILocalStorageService>(new FakeLocalStorage());
        Services.AddScoped<ProfileService>();
        Services.AddSingleton<IBookService>(new FakeBookService([]));
        Services.AddSingleton(TimeProvider.System);
        Services.AddScoped<LibraryState>();
        _auth = AddAuthorization();
    }

    private void GirisYap(string adSoyad, string rol)
    {
        _auth.SetAuthorized(adSoyad);
        _auth.SetRoles(rol);
        _auth.SetClaims(new Claim(CurrentUser.FullNameClaim, adSoyad));
    }

    private List<string?> Linkler(IRenderedComponent<NavMenu> cut) =>
        cut.FindAll("nav a.nav-link").Select(a => a.GetAttribute("href")).ToList();

    [Fact]
    public void Giris_yapilmamissa_giris_ve_kayit_linkleri_olmali()
    {
        var cut = Render<NavMenu>();

        var linkler = Linkler(cut);
        Assert.Contains("books", linkler);
        Assert.Contains(linkler, l => l!.StartsWith("Account/Login"));
        Assert.Contains("Account/Register", linkler);
        Assert.DoesNotContain("my-loans", linkler);
        Assert.DoesNotContain("staff/loans", linkler);
        Assert.DoesNotContain("staff/books", linkler);
        Assert.Empty(cut.FindAll("form[action='Account/Logout']"));
    }

    [Fact]
    public void Uye_odunc_kayitlarini_gormeli_yonetim_linklerini_gormemeli()
    {
        GirisYap("Deniz Yılmaz", Roles.Member);

        var cut = Render<NavMenu>();

        var linkler = Linkler(cut);
        Assert.Contains("my-loans", linkler);
        Assert.DoesNotContain("staff/loans", linkler);
        Assert.DoesNotContain("staff/books", linkler);
    }

    [Fact]
    public void Gorevli_yonetim_linklerini_gormeli_odunc_kayitlarini_gormemeli()
    {
        GirisYap("Selin Kaya", Roles.Staff);

        var cut = Render<NavMenu>();

        var linkler = Linkler(cut);
        Assert.Contains("staff/loans", linkler);
        Assert.Contains("staff/books", linkler);
        Assert.DoesNotContain("my-loans", linkler);
    }

    [Theory]
    [InlineData(Roles.Member)]
    [InlineData(Roles.Staff)]
    public void Giris_yapinca_ad_soyad_hesabim_ve_cikis_olmali(string rol)
    {
        GirisYap("Deniz Yılmaz", rol);

        var cut = Render<NavMenu>();

        Assert.Equal("Deniz Yılmaz", cut.Find(".nav-user .user-name").TextContent);
        Assert.Contains("Account/Manage", Linkler(cut));
        Assert.DoesNotContain(Linkler(cut), l => l!.StartsWith("Account/Login"));

        // Çıkış GET linki değil, antiforgery korumalı bir POST formu.
        var form = cut.Find("form[action='Account/Logout']");
        Assert.Equal("post", form.GetAttribute("method"));
    }

    [Fact]
    public void Telefon_menu_dugmesi_C_kodu_olmadan_calismali()
    {
        var cut = Render<NavMenu>();

        // Düğme bir onay kutusu; aç/kapat CSS ile yapılıyor. Bu sayede statik render edilen
        // hesap sayfalarında da çalışıyor (#77'de kalan sorun).
        var dugme = cut.Find(".navbar-toggler");
        Assert.Equal("checkbox", dugme.GetAttribute("type"));
        Assert.Equal("Menüyü aç/kapat", dugme.GetAttribute("aria-label"));
    }
}
