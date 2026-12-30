using Bunit;
using KutuphaneOdunc.Components.Pages;
using KutuphaneOdunc.Models;
using KutuphaneOdunc.Services;
using KutuphaneOdunc.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;

namespace KutuphaneOdunc.Tests.Pages;

public class LoanDetailPageTests : BunitContext
{
    private const string Kod = "LIB-2026-101";
    private const string KitapAdi = "Yazılım Tasarımına Giriş";
    private static readonly DateTime Bugun = new(2026, 11, 10);

    private readonly FakeLoanService _servis = new();
    private readonly FakeCurrentUser _user = new();
    private readonly LoanNotifier _haberci = new();

    public LoanDetailPageTests()
    {
        _servis.Kayitlar.Add(new LoanView(Kod, "B001", KitapAdi, "Ayşe Yılmaz", "ayse@ornek.com",
            Bugun.AddDays(-9), Bugun.AddDays(5), IsExtended: false, ReturnedAt: null));
        _user.GirisYap(TestData.Uye("Ayşe Yılmaz", "ayse@ornek.com"), Roles.Member);

        Services.AddSingleton<ILoanService>(_servis);
        Services.AddSingleton<ICurrentUser>(_user);
        Services.AddSingleton<ICatalogService>(new FakeCatalogService(
            new BookView("B001", KitapAdi, "Yazar", 1, "Bilim", "Yayınevi", 2022, "images/B001.svg", 5, 4)));
        Services.AddSingleton<TimeProvider>(new FixedTimeProvider(Bugun));
        Services.AddSingleton<ToastService>();
        Services.AddSingleton(_haberci);
    }

    private IRenderedComponent<LoanDetail> SayfayiAc() => Render<LoanDetail>(p => p.Add(x => x.Code, Kod));

    [Fact]
    public void Sahibi_kaydin_ayrintisini_gormeli()
    {
        var cut = SayfayiAc();

        Assert.Equal(KitapAdi, cut.Find(".loan-status h3").TextContent.Trim());
        Assert.Contains(Kod, cut.Find(".facts").TextContent);
        Assert.Equal("images/B001.svg", cut.Find(".cover").GetAttribute("src"));
        Assert.Equal("my-loans", cut.Find(".back-link").GetAttribute("href"));
        Assert.NotNull(cut.Find(".extend-button"));
    }

    [Fact]
    public void Yetki_yoksa_kaydin_hicbir_bilgisi_gorunmemeli()
    {
        _servis.Erisim = LoanAccessStatus.Forbidden;

        var cut = SayfayiAc();

        Assert.Equal("Bu kayda erişim yetkiniz yok.", cut.Find("[role=alert]").TextContent);
        Assert.Empty(cut.FindAll(".loan-status"));
        Assert.DoesNotContain(KitapAdi, cut.Markup);
        Assert.DoesNotContain("Ayşe Yılmaz", cut.Markup);
    }

    [Fact]
    public void Olmayan_kayitta_bulunamadi_mesaji_gorunmeli()
    {
        _servis.Erisim = LoanAccessStatus.NotFound;

        Assert.Equal("Kayıt bulunamadı.", SayfayiAc().Find("[role=alert]").TextContent);
    }

    [Fact]
    public void Gorevli_kaydi_salt_okunur_gormeli()
    {
        _user.GirisYap(TestData.Uye("Selin Kaya", "gorevli@kutuphane.test"), Roles.Staff);

        var cut = SayfayiAc();

        Assert.Contains("Ayşe Yılmaz", cut.Find(".borrower").TextContent);
        Assert.Empty(cut.FindAll(".extend-button"));
        Assert.Equal("staff/loans", cut.Find(".back-link").GetAttribute("href"));
    }

    [Fact]
    public void Uzatinca_yeni_teslim_tarihi_gorunmeli()
    {
        var cut = SayfayiAc();

        cut.Find(".extend-button").Click();

        cut.WaitForAssertion(() => Assert.Contains("22.11.2026", cut.Find(".facts").TextContent));
        Assert.Contains("uzatıldı", cut.Find(".feedback").TextContent);
        Assert.True(cut.Find(".extend-button").HasAttribute("disabled"));
    }
}
