using Bunit;
using KutuphaneOdunc.Components.Pages;
using KutuphaneOdunc.Models;
using KutuphaneOdunc.Services;
using KutuphaneOdunc.Tests.Fakes;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace KutuphaneOdunc.Tests.Pages;

public class MyLoansPageTests : BunitContext
{
    private static readonly DateTime Bugun = new(2026, 11, 10);

    private readonly FakeLoanService _servis = new();
    private readonly ToastService _toasts = new();
    private readonly LoanNotifier _haberci = new();

    public MyLoansPageTests()
    {
        Services.AddSingleton<ILoanService>(_servis);
        Services.AddSingleton<TimeProvider>(new FixedTimeProvider(Bugun));
        Services.AddSingleton(_toasts);
        Services.AddSingleton(_haberci);
    }

    private void KayitEkle(string kod, string kitap, DateTime teslim, DateTime? iade = null) =>
        _servis.Kayitlar.Add(new LoanView(kod, "B001", kitap, "Ayşe Yılmaz", "ayse@ornek.com",
            teslim.AddDays(-14), teslim, IsExtended: false, iade));

    private static List<string> Basliklar(IRenderedComponent<MyLoans> cut, string bolum) =>
        cut.FindAll($".{bolum} .loan-status h3").Select(h => h.TextContent.Trim()).ToList();

    [Fact]
    public void Kayit_yoksa_bos_mesaj_ve_kitaplar_linki_gorunmeli()
    {
        var cut = Render<MyLoans>();

        Assert.Contains("Henüz ödünç kaydınız yok.", cut.Find(".empty").TextContent);
        Assert.Equal("books", cut.Find(".empty a").GetAttribute("href"));
        Assert.Empty(cut.FindAll(".loan-status"));
        Assert.Empty(cut.FindAll(".loan-summary"));
    }

    [Fact]
    public void Kayitlar_yuklenemezse_hata_mesaji_gorunmeli()
    {
        _servis.HataVer = true;

        var cut = Render<MyLoans>();

        Assert.Contains("Ödünç kayıtları yüklenemedi.", cut.Find("[role=alert]").TextContent);
    }

    [Fact]
    public void Aktif_ve_gecikmis_kayitlar_ustte_iade_edilenler_Gecmiste_listelenmeli()
    {
        KayitEkle("LIB-2026-101", "Aktif Kitap", teslim: Bugun.AddDays(5));
        KayitEkle("LIB-2026-102", "Gecikmiş Kitap", teslim: Bugun.AddDays(-2));
        KayitEkle("LIB-2026-103", "Eski Kitap", teslim: Bugun.AddDays(-4), iade: Bugun.AddDays(-6));
        KayitEkle("LIB-2026-104", "Yeni İade", teslim: Bugun.AddDays(-4), iade: Bugun.AddDays(-5));

        var cut = Render<MyLoans>();

        Assert.Equal(new[] { "Gecikmiş Kitap", "Aktif Kitap" }, Basliklar(cut, "current"));
        Assert.Equal(new[] { "Yeni İade", "Eski Kitap" }, Basliklar(cut, "history"));
    }

    [Fact]
    public void Iade_edilmis_kayit_yoksa_Gecmis_bolumu_gorunmemeli()
    {
        KayitEkle("LIB-2026-101", "Kitap", teslim: Bugun.AddDays(5));

        Assert.Empty(Render<MyLoans>().FindAll(".history"));
    }

    [Fact]
    public void Ozet_kayit_sayilarini_gostermeli()
    {
        KayitEkle("LIB-2026-101", "Kitap 1", teslim: Bugun.AddDays(5));
        KayitEkle("LIB-2026-102", "Kitap 2", teslim: Bugun.AddDays(-2));
        KayitEkle("LIB-2026-103", "Kitap 3", teslim: Bugun.AddDays(-4), iade: Bugun.AddDays(-6));

        var cut = Render<MyLoans>();

        Assert.Equal(new[] { "1", "1", "1" }, cut.FindAll(".loan-summary .count").Select(c => c.TextContent));
    }

    [Fact]
    public void Kart_kaydin_kendi_sayfasina_link_vermeli()
    {
        KayitEkle("LIB-2026-101", "Kitap", teslim: Bugun.AddDays(5));

        Assert.Equal("my-loans/LIB-2026-101", Render<MyLoans>().Find(".loan-status h3 a").GetAttribute("href"));
    }

    [Fact]
    public void Uzatinca_kart_guncellenmeli_mesaj_ve_bildirim_gorunmeli()
    {
        KayitEkle("LIB-2026-101", "Kitap", teslim: Bugun.AddDays(5));
        var cut = Render<MyLoans>();

        cut.Find(".extend-button").Click();

        cut.WaitForAssertion(() => Assert.NotNull(cut.Find(".badge-extended")));
        Assert.Contains("22.11.2026", cut.Find(".facts").TextContent);
        Assert.True(cut.Find(".extend-button").HasAttribute("disabled"));
        Assert.Equal("Süre 7 gün uzatıldı.", cut.Find(".alert-success.feedback").TextContent.Trim());
        Assert.Equal(ToastKind.Success, Assert.Single(_toasts.Messages).Kind);
    }

    [Fact]
    public void Uzatma_reddedilirse_servisin_mesaji_gorunmeli()
    {
        KayitEkle("LIB-2026-101", "Kitap", teslim: Bugun.AddDays(5));
        _servis.UzatmaSonucu = OperationResult.Fail("Gecikmiş kaydın süresi uzatılamaz.");
        var cut = Render<MyLoans>();

        cut.Find(".extend-button").Click();

        cut.WaitForAssertion(() =>
            Assert.Equal("Gecikmiş kaydın süresi uzatılamaz.", cut.Find(".alert-danger.feedback").TextContent.Trim()));
        Assert.Equal("alert", cut.Find(".feedback").GetAttribute("role"));
        Assert.Equal(ToastKind.Error, Assert.Single(_toasts.Messages).Kind);
    }

    [Fact]
    public void Uzatma_sonrasi_odak_mesaj_kutusuna_tasinmali()
    {
        KayitEkle("LIB-2026-101", "Kitap", teslim: Bugun.AddDays(5));
        var cut = Render<MyLoans>();

        cut.Find(".extend-button").Click();

        cut.WaitForAssertion(() =>
        {
            var focus = JSInterop.VerifyFocusAsyncInvoke();
            var reference = (ElementReference)focus.Arguments[0]!;
            Assert.Equal(reference.Id, cut.Find(".feedback").GetAttribute("blazor:elementreference"));
        });
    }

    [Fact]
    public void Uzatinca_menuye_haber_verilmeli()
    {
        var haber = 0;
        _haberci.Changed += () => haber++;
        KayitEkle("LIB-2026-101", "Kitap", teslim: Bugun.AddDays(5));
        var cut = Render<MyLoans>();

        cut.Find(".extend-button").Click();

        cut.WaitForAssertion(() => Assert.Equal(1, haber));
    }
}
