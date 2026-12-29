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
    private readonly FakeLoanService _odunc = new();

    public MenuYetkiTests()
    {
        Services.AddSingleton(TimeProvider.System);
        Services.AddScoped<LoanNotifier>();
        Services.AddSingleton<ILoanService>(_odunc);
        Services.AddScoped<ICurrentUser, CurrentUser>();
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
        Assert.Equal("DY", cut.Find(".nav-user .avatar").TextContent);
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

    // #85: görevli menüsünde gecikmiş kayıt sayısı

    private void Kayit(string kod, int teslimeKalanGun, bool iade = false)
    {
        var teslim = _odunc.Bugun.AddDays(teslimeKalanGun);
        _odunc.Kayitlar.Add(new LoanView(kod, "B001", "Kitap", "Deniz Yılmaz", "uye1@kutuphane.test",
            teslim.AddDays(-14), teslim, IsExtended: false, iade ? teslim : null));
    }

    private static AngleSharp.Dom.IElement? GorevliRozeti(IRenderedComponent<NavMenu> cut) =>
        cut.FindAll("nav a[href='staff/loans'] .loan-badge").SingleOrDefault();

    [Fact]
    public void Gorevli_menusunde_gecikmis_kayit_sayisi_gorunmeli()
    {
        Kayit("LIB-2026-101", teslimeKalanGun: -6);
        Kayit("LIB-2026-102", teslimeKalanGun: -1);
        Kayit("LIB-2026-103", teslimeKalanGun: 5);
        Kayit("LIB-2026-104", teslimeKalanGun: -10, iade: true);
        GirisYap("Selin Kaya", Roles.Staff);

        var cut = Render<NavMenu>();

        cut.WaitForAssertion(() => Assert.Equal("2", GorevliRozeti(cut)?.TextContent));
        Assert.Contains("overdue", GorevliRozeti(cut)!.ClassList);
        Assert.Contains("(2 gecikmiş kayıt)", cut.Find("nav a[href='staff/loans']").TextContent);
    }

    [Fact]
    public void Gecikmis_kayit_yoksa_gorevli_rozeti_olmamali()
    {
        Kayit("LIB-2026-103", teslimeKalanGun: 5);
        GirisYap("Selin Kaya", Roles.Staff);

        var cut = Render<NavMenu>();

        Assert.Null(GorevliRozeti(cut));
    }

    [Fact]
    public void Iade_haberiyle_gorevli_rozeti_guncellenmeli()
    {
        Kayit("LIB-2026-101", teslimeKalanGun: -6);
        GirisYap("Selin Kaya", Roles.Staff);
        var cut = Render<NavMenu>();
        cut.WaitForAssertion(() => Assert.Equal("1", GorevliRozeti(cut)?.TextContent));

        _odunc.Kayitlar[0] = _odunc.Kayitlar[0] with { ReturnedAt = _odunc.Bugun };
        Services.GetRequiredService<LoanNotifier>().Notify();

        cut.WaitForAssertion(() => Assert.Null(GorevliRozeti(cut)));
    }
}
