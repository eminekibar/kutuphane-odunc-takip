using Bunit;
using System.Security.Claims;
using KutuphaneOdunc.Components.Layout;
using KutuphaneOdunc.Models;
using KutuphaneOdunc.Components.Pages;
using KutuphaneOdunc.Services;
using KutuphaneOdunc.Tests.Fakes;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace KutuphaneOdunc.Tests.Layout;

public class LayoutTests : BunitContext
{
    private static readonly DateTime Bugun = new(2026, 11, 10);

    private readonly FakeLoanService _odunc = new();
    private readonly LoanNotifier _haberci = new();

    public LayoutTests()
    {
        Services.AddSingleton<TimeProvider>(new FixedTimeProvider(Bugun));
        Services.AddSingleton(_haberci);
        Services.AddSingleton<ILoanService>(_odunc);
        Services.AddScoped<ICurrentUser, CurrentUser>();

        // Ödünç Kayıtlarım linki ve rozet sadece üyeye görünüyor; testler üye oturumuyla başlıyor.
        // Rol testleri oturumu kendileri değiştiriyor (bkz. MenuYetkiTests).
        var auth = AddAuthorization();
        auth.SetAuthorized("uye1@kutuphane.test");
        auth.SetRoles(Roles.Member);
        auth.SetClaims(new Claim(CurrentUser.FullNameClaim, "Deniz Yılmaz"));
    }

    private void Kayit(string kod, DateTime teslim, DateTime? iade = null) => _odunc.Kayitlar.Add(new LoanView(
        kod, "B001", "Kitap", "Deniz Yılmaz", "uye1@kutuphane.test", teslim.AddDays(-14), teslim, IsExtended: false, iade));

    private void IadeEt(int sira) => _odunc.Kayitlar[sira] = _odunc.Kayitlar[sira] with { ReturnedAt = Bugun };

    [Fact]
    public void Menude_kitaplar_ve_odunc_kayitlarim_linkleri_olmali()
    {
        var cut = Render<NavMenu>();

        var linkler = cut.FindAll("a.nav-link").Select(a => a.GetAttribute("href")).ToList();

        Assert.Contains("books", linkler);
        Assert.Contains("my-loans", linkler);
    }

    // Ödünç rozeti (#45, #87)

    [Fact]
    public void Kayit_yokken_rozet_olmamali()
    {
        Assert.Empty(Render<NavMenu>().FindAll(".loan-badge"));
    }

    [Fact]
    public void Iki_aktif_kayitta_rozet_2_olmali()
    {
        Kayit("LIB-2026-101", teslim: Bugun.AddDays(5));
        Kayit("LIB-2026-102", teslim: Bugun.AddDays(10));

        var cut = Render<NavMenu>();

        var rozet = cut.Find("a[href='my-loans'] .loan-badge");
        Assert.Equal("2", rozet.TextContent);
        Assert.DoesNotContain("overdue", rozet.ClassList);
        Assert.Equal("true", rozet.GetAttribute("aria-hidden"));
        Assert.Equal("(2 iade edilmemiş kayıt)", cut.Find("a[href='my-loans'] .visually-hidden").TextContent);
    }

    [Fact]
    public void Gecikmis_kayit_varken_rozet_kirmizi_olmali()
    {
        Kayit("LIB-2026-101", teslim: Bugun.AddDays(5));
        Kayit("LIB-2026-102", teslim: Bugun.AddDays(-2));
        Kayit("LIB-2026-103", teslim: Bugun.AddDays(-4), iade: Bugun.AddDays(-6));

        var cut = Render<NavMenu>();

        // İade edilmiş kayıt sayılmaz: 1 aktif + 1 gecikmiş.
        var rozet = cut.Find(".loan-badge");
        Assert.Equal("2", rozet.TextContent);
        Assert.Contains("overdue", rozet.ClassList);
        Assert.Equal("(2 iade edilmemiş kayıt, 1 gecikmiş)", cut.Find("a[href='my-loans'] .visually-hidden").TextContent);
    }

    [Fact]
    public void Haber_gelince_rozet_yeniden_okunmali()
    {
        var cut = Render<NavMenu>();

        Kayit("LIB-2026-101", teslim: Bugun.AddDays(5));
        Kayit("LIB-2026-102", teslim: Bugun.AddDays(10));
        Assert.Empty(cut.FindAll(".loan-badge"));
        _haberci.Notify();
        cut.WaitForAssertion(() => Assert.Equal("2", cut.Find(".loan-badge").TextContent));

        IadeEt(0);
        IadeEt(1);
        _haberci.Notify();
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(".loan-badge")));
    }

    [Fact]
    public void Sayfa_degisince_rozet_yeniden_okunmali()
    {
        var cut = Render<NavMenu>();
        Kayit("LIB-2026-101", teslim: Bugun.AddDays(5));

        Services.GetRequiredService<NavigationManager>().NavigateTo("my-loans");

        cut.WaitForAssertion(() => Assert.Equal("1", cut.Find(".loan-badge").TextContent));
    }

    [Fact]
    public void Kayitlar_okunamazsa_menu_rozetsiz_acilmali()
    {
        _odunc.HataVer = true;

        var cut = Render<NavMenu>();

        Assert.NotNull(cut.Find("a[href='my-loans']"));
        Assert.Empty(cut.FindAll(".loan-badge"));
    }

    [Fact]
    public async Task Menu_kapaninca_abonelik_birakilmali()
    {
        Render<NavMenu>();
        await DisposeComponentsAsync();

        // Abonelik kalsaydı menü kayıtları okumaya çalışır, kapanmış bileşen hata verirdi.
        var alan = typeof(LoanNotifier).GetField(nameof(LoanNotifier.Changed),
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        Assert.Null(alan.GetValue(_haberci));
    }

    [Fact]
    public void Layoutta_bildirim_alani_olmali()
    {
        Services.AddScoped<KutuphaneOdunc.Services.ToastService>();

        var cut = Render<MainLayout>();

        Assert.NotNull(cut.Find(".toast-host"));
    }

    [Fact]
    public void Ana_sayfa_kitaplar_sayfasina_yonlendirmeli()
    {
        var navigation = Services.GetRequiredService<NavigationManager>();

        Render<Home>();

        Assert.EndsWith("/books", navigation.Uri);
    }
}
