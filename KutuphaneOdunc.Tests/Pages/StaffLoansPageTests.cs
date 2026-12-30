using Bunit;
using KutuphaneOdunc.Models;
using KutuphaneOdunc.Services;
using KutuphaneOdunc.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using StaffLoans = KutuphaneOdunc.Components.Pages.Staff.Loans;

namespace KutuphaneOdunc.Tests.Pages;

// /staff/loans (#85). İade kuralları (tekrar iade, kopya sayısı) LoanServiceTests ve ConcurrencyTests'te;
// burada sayfanın listeleri ve servisin sonucunu doğru gösterdiği deneniyor.
public class StaffLoansPageTests : BunitContext
{
    private static readonly DateTime Bugun = new(2026, 11, 10);

    private readonly FakeLoanService _servis = new() { Bugun = Bugun };
    private readonly ToastService _toasts = new();
    private readonly LoanNotifier _haberci = new();

    public StaffLoansPageTests()
    {
        Services.AddSingleton<ILoanService>(_servis);
        Services.AddSingleton<TimeProvider>(new FixedTimeProvider(Bugun));
        Services.AddSingleton(_toasts);
        Services.AddSingleton(_haberci);

        Kayit("LIB-2026-101", "Veri Yapıları ve Algoritmalar", "Deniz Yılmaz", teslimeKalanGun: -6);
        Kayit("LIB-2026-102", "Rüzgârın Getirdiği Mektuplar", "Deniz Yılmaz", teslimeKalanGun: 9);
        Kayit("LIB-2026-103", "Osmanlı'da Gündelik Hayat", "Can Aydın", teslimeKalanGun: -4, iade: Bugun.AddDays(-6));
        Kayit("LIB-2026-105", "Etik Üzerine Sorular", "Can Aydın", teslimeKalanGun: -1);
    }

    private void Kayit(string kod, string kitap, string uye, int teslimeKalanGun, DateTime? iade = null) =>
        _servis.Kayitlar.Add(new LoanView(kod, "B001", kitap, uye, "uye@kutuphane.test",
            Bugun.AddDays(teslimeKalanGun - 14), Bugun.AddDays(teslimeKalanGun), IsExtended: false, iade));

    private static List<string> Kodlar(IRenderedComponent<StaffLoans> cut) =>
        cut.FindAll(".loan-row .code").Select(c => c.TextContent).ToList();

    private static void IadeEt(IRenderedComponent<StaffLoans> cut, string kod)
    {
        cut.FindAll(".loan-row").Single(r => r.QuerySelector(".code")!.TextContent == kod)
            .QuerySelector(".return-button")!.Click();
        cut.Find(".confirm-yes").Click();
    }

    [Fact]
    public void Acilista_gecikenler_en_cok_geciken_ustte_listelenmeli()
    {
        var cut = Render<StaffLoans>();

        Assert.Equal(["LIB-2026-101", "LIB-2026-105"], Kodlar(cut));
        Assert.Equal("true", cut.Find(".view-overdue").GetAttribute("aria-pressed"));
        Assert.Equal("2", cut.Find(".view-overdue .count").TextContent);
        Assert.Equal("6 gün gecikti", cut.Find(".overdue-days").TextContent);
    }

    [Fact]
    public void Gecikmis_kayit_yoksa_mesaj_gorunmeli()
    {
        _servis.Kayitlar.RemoveAll(l => l.Code is "LIB-2026-101" or "LIB-2026-105");

        var cut = Render<StaffLoans>();

        Assert.Equal("Gecikmiş kayıt yok.", cut.Find(".empty").TextContent);
        Assert.Empty(cut.FindAll(".view-overdue .count"));
    }

    [Fact]
    public void Butun_kayitlar_gorunumu_iade_edilenleri_de_gostermeli()
    {
        var cut = Render<StaffLoans>();

        cut.Find(".view-all").Click();

        Assert.Equal(4, Kodlar(cut).Count);
        Assert.Contains("4 kayıt listeleniyor", cut.Find(".result-count").TextContent);
        Assert.Equal("true", cut.Find(".view-all").GetAttribute("aria-pressed"));
    }

    [Theory]
    [InlineData("Active", new[] { "LIB-2026-102" })]
    [InlineData("Overdue", new[] { "LIB-2026-101", "LIB-2026-105" })]
    [InlineData("Returned", new[] { "LIB-2026-103" })]
    public void Durum_suzgeci_calismali(string durum, string[] beklenen)
    {
        var cut = Render<StaffLoans>();
        cut.Find(".view-all").Click();

        cut.Find("#loan-state").Change(durum);

        Assert.Equal(beklenen.Order(), Kodlar(cut).Order());
    }

    [Theory]
    [InlineData("LIB-2026-103", "LIB-2026-103")]
    [InlineData("etik", "LIB-2026-105")]
    [InlineData("osmanlı", "LIB-2026-103")]
    public void Arama_kod_kitap_veya_uye_adiyla_calismali(string arama, string beklenen)
    {
        var cut = Render<StaffLoans>();
        cut.Find(".view-all").Click();

        cut.Find("#loan-search").Input(arama);

        Assert.Equal([beklenen], Kodlar(cut));
    }

    [Fact]
    public void Arama_uye_adiyla_birden_fazla_kayit_bulmali()
    {
        var cut = Render<StaffLoans>();
        cut.Find(".view-all").Click();

        cut.Find("#loan-search").Input("can aydın");

        Assert.Equal(["LIB-2026-103", "LIB-2026-105"], Kodlar(cut).Order());
    }

    [Fact]
    public void Iade_onaylaninca_kayit_gecikenlerden_kalkmali_ve_bildirim_gorunmeli()
    {
        var cut = Render<StaffLoans>();

        IadeEt(cut, "LIB-2026-101");

        cut.WaitForAssertion(() => Assert.Equal(["LIB-2026-105"], Kodlar(cut)));
        Assert.Equal(["LIB-2026-101"], _servis.IadeIstekleri);
        Assert.Equal("İade alındı. Veri Yapıları ve Algoritmalar için kullanılabilir kopya: 1.", cut.Find(".feedback").TextContent.Trim());
        Assert.Equal(ToastKind.Success, _toasts.Messages.Single().Kind);
        Assert.Equal("1", cut.Find(".view-overdue .count").TextContent);
    }

    [Fact]
    public void Iade_edilen_kayit_butun_kayitlarda_iade_edildi_gorunmeli()
    {
        var cut = Render<StaffLoans>();
        IadeEt(cut, "LIB-2026-101");

        cut.Find(".view-all").Click();

        var satir = cut.FindAll(".loan-row").Single(r => r.QuerySelector(".code")!.TextContent == "LIB-2026-101");
        Assert.Equal("İade edildi", satir.QuerySelector(".state-text")!.TextContent);
        Assert.Null(satir.QuerySelector(".return-button"));
    }

    // Başka bir görevli az önce iade etti: servis reddeder, mesaj gösterilir ve liste yeniden okunur.
    [Fact]
    public void Zaten_iade_edilmisse_servis_mesaji_gorunmeli_ve_liste_yenilenmeli()
    {
        const string Mesaj = "Bu kayıt zaten iade edilmiş; kopya sayısı değişmedi.";
        _servis.IadeSonucu = OperationResult.Fail(Mesaj);
        var cut = Render<StaffLoans>();

        // Sayfa açıkken kayıt başka bir yerden iade edildi.
        var i = _servis.Kayitlar.FindIndex(l => l.Code == "LIB-2026-101");
        _servis.Kayitlar[i] = _servis.Kayitlar[i] with { ReturnedAt = Bugun };
        IadeEt(cut, "LIB-2026-101");

        cut.WaitForAssertion(() => Assert.Equal(Mesaj, cut.Find(".feedback[role=alert]").TextContent.Trim()));
        Assert.Equal(["LIB-2026-105"], Kodlar(cut));
        Assert.Equal(ToastKind.Error, _toasts.Messages.Single().Kind);
    }

    [Fact]
    public void Kayitlar_yuklenemezse_hata_mesaji_gorunmeli()
    {
        _servis.HataVer = true;

        var cut = Render<StaffLoans>();

        Assert.Contains("Ödünç kayıtları yüklenemedi.", cut.Find("[role=alert]").TextContent);
    }

    [Fact]
    public void Iade_sonrasi_odak_sonuca_tasinmali()
    {
        var cut = Render<StaffLoans>();

        IadeEt(cut, "LIB-2026-101");

        cut.WaitForAssertion(() =>
        {
            var focus = JSInterop.VerifyFocusAsyncInvoke(calledTimes: 2);
            var reference = (Microsoft.AspNetCore.Components.ElementReference)focus[1].Arguments[0]!;
            Assert.Equal(reference.Id, cut.Find(".feedback").GetAttribute("blazor:elementreference"));
        });
    }

    // #87: özet ve menü rozeti

    [Fact]
    public void Ozet_suzgecten_bagimsiz_butun_kayitlari_saymali()
    {
        var cut = Render<StaffLoans>();
        cut.Find(".view-all").Click();
        cut.Find("#loan-state").Change("Returned");

        Assert.Equal(["1", "2", "1"], cut.FindAll(".loan-summary .count").Select(c => c.TextContent));
    }

    [Fact]
    public void Iade_sonrasi_ozet_yenilenmeli_ve_menuye_haber_verilmeli()
    {
        var haber = 0;
        _haberci.Changed += () => haber++;
        var cut = Render<StaffLoans>();

        IadeEt(cut, "LIB-2026-101");

        cut.WaitForAssertion(() =>
            Assert.Equal(["1", "1", "2"], cut.FindAll(".loan-summary .count").Select(c => c.TextContent)));
        Assert.Equal(1, haber);
    }
}
