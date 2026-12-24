using Bunit;
using KutuphaneOdunc.Components.Shared;
using KutuphaneOdunc.Models;

namespace KutuphaneOdunc.Tests.Components;

// #85: görevlinin kayıt tablosu. Gecikme günü, iade edilmiş satır ve satır içi onay sorusu.
public class StaffLoanTableTests : BunitContext
{
    private static readonly DateTime Bugun = new(2026, 11, 10);

    private static LoanView Kayit(string kod, int teslimeKalanGun, DateTime? iade = null) =>
        new(kod, "B003", "Veri Yapıları ve Algoritmalar", "Deniz Yılmaz", "uye1@kutuphane.test",
            Bugun.AddDays(teslimeKalanGun - 14), Bugun.AddDays(teslimeKalanGun), IsExtended: false, iade);

    private IRenderedComponent<StaffLoanTable> Ciz(IReadOnlyList<LoanView> kayitlar, Func<string, Task>? onReturn = null,
        bool gecikmeGunu = true) =>
        Render<StaffLoanTable>(p => p
            .Add(x => x.Loans, kayitlar)
            .Add(x => x.Today, Bugun)
            .Add(x => x.ShowOverdueDays, gecikmeGunu)
            .Add(x => x.OnReturn, onReturn ?? (_ => Task.CompletedTask)));

    [Fact]
    public void Satirda_kod_kitap_uye_ve_son_teslim_gorunmeli()
    {
        var cut = Ciz([Kayit("LIB-2026-102", teslimeKalanGun: 9)]);

        Assert.Equal("LIB-2026-102", cut.Find(".code").TextContent);
        Assert.Equal("Veri Yapıları ve Algoritmalar", cut.Find(".book-title").TextContent);
        Assert.Equal("Deniz Yılmaz", cut.Find(".member-name").TextContent);
        Assert.Equal("uye1@kutuphane.test", cut.Find(".member-email").TextContent);
        Assert.Equal("19.11.2026", cut.Find(".due").TextContent);
        Assert.Equal("Aktif", cut.Find(".state-text").TextContent);
    }

    [Theory]
    [InlineData(-1, "1 gün gecikti")]
    [InlineData(-6, "6 gün gecikti")]
    [InlineData(-30, "30 gün gecikti")]
    public void Gecikme_gunu_son_teslimden_bugune_kadar_hesaplanmali(int teslimeKalanGun, string beklenen)
    {
        var cut = Ciz([Kayit("LIB-2026-101", teslimeKalanGun)]);

        Assert.Equal("Gecikmiş", cut.Find(".state-text").TextContent);
        Assert.Equal(beklenen, cut.Find(".overdue-days").TextContent);
        Assert.Contains("overdue", cut.Find(".loan-row").ClassList);
    }

    // Son teslim günü bugünse kayıt henüz gecikmiş sayılmaz (LoanRules).
    [Fact]
    public void Son_teslim_gunu_bugunse_gecikmis_sayilmamali()
    {
        var cut = Ciz([Kayit("LIB-2026-101", teslimeKalanGun: 0)]);

        Assert.Equal("Aktif", cut.Find(".state-text").TextContent);
        Assert.Empty(cut.FindAll(".overdue-days"));
    }

    [Fact]
    public void Gecikme_gunu_istenmezse_gosterilmemeli()
    {
        var cut = Ciz([Kayit("LIB-2026-101", teslimeKalanGun: -6)], gecikmeGunu: false);

        Assert.Equal("Gecikmiş", cut.Find(".state-text").TextContent);
        Assert.Empty(cut.FindAll(".overdue-days"));
    }

    [Fact]
    public void Iade_edilmis_satirda_iade_tarihi_olmali_buton_olmamali()
    {
        var cut = Ciz([Kayit("LIB-2026-103", teslimeKalanGun: -4, iade: Bugun.AddDays(-6))]);

        Assert.Equal("İade edildi", cut.Find(".state-text").TextContent);
        Assert.Equal("04.11.2026", cut.Find(".returned-at").TextContent);
        Assert.Empty(cut.FindAll(".return-button"));
    }

    [Fact]
    public void Iade_butonuna_basinca_satirda_onay_sorulmali()
    {
        var cut = Ciz([Kayit("LIB-2026-101", teslimeKalanGun: -6)]);

        cut.Find(".return-button").Click();

        Assert.Equal("LIB-2026-101 kodlu kaydın iadesini onaylıyor musunuz?", cut.Find(".confirm-text").TextContent.Trim());
        Assert.Empty(cut.FindAll(".return-button"));
        JSInterop.VerifyFocusAsyncInvoke();
    }

    [Fact]
    public void Vazgec_hicbir_islem_yapmamali_ve_butonu_geri_getirmeli()
    {
        var cagrilar = new List<string>();
        var cut = Ciz([Kayit("LIB-2026-101", teslimeKalanGun: -6)], kod => { cagrilar.Add(kod); return Task.CompletedTask; });

        cut.Find(".return-button").Click();
        cut.Find(".confirm-no").Click();

        Assert.Empty(cagrilar);
        Assert.Empty(cut.FindAll(".confirm"));
        Assert.NotNull(cut.Find(".return-button"));
    }

    [Fact]
    public void Evet_OnReturn_u_kayit_koduyla_cagirmali()
    {
        var cagrilar = new List<string>();
        var cut = Ciz([Kayit("LIB-2026-101", teslimeKalanGun: -6), Kayit("LIB-2026-102", teslimeKalanGun: 9)],
            kod => { cagrilar.Add(kod); return Task.CompletedTask; });

        cut.FindAll(".return-button")[1].Click();
        cut.Find(".confirm-yes").Click();

        Assert.Equal(["LIB-2026-102"], cagrilar);
        Assert.Empty(cut.FindAll(".confirm"));
    }

    [Fact]
    public void Iade_surerken_butonlar_pasif_olmali()
    {
        var bekleyen = new TaskCompletionSource();
        var cut = Ciz([Kayit("LIB-2026-101", teslimeKalanGun: -6), Kayit("LIB-2026-102", teslimeKalanGun: 9)],
            _ => bekleyen.Task);

        cut.FindAll(".return-button")[0].Click();
        cut.Find(".confirm-yes").Click();

        Assert.True(cut.Find(".confirm-yes").HasAttribute("disabled"));
        Assert.Equal("İşleniyor…", cut.Find(".confirm-yes").TextContent.Trim());
        Assert.True(cut.Find(".return-button").HasAttribute("disabled"));

        cut.InvokeAsync(bekleyen.SetResult);
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(".confirm")));
    }

    [Fact]
    public void Iade_butonunun_okunan_adi_kodu_ve_kitabi_icermeli()
    {
        var cut = Ciz([Kayit("LIB-2026-101", teslimeKalanGun: -6)]);

        Assert.Equal("İadeyi onayla: LIB-2026-101, Veri Yapıları ve Algoritmalar",
            cut.Find(".return-button").GetAttribute("aria-label"));
    }

    [Fact]
    public void Liste_bossa_verilen_mesaj_gorunmeli()
    {
        var cut = Render<StaffLoanTable>(p => p
            .Add(x => x.Loans, Array.Empty<LoanView>())
            .Add(x => x.Today, Bugun)
            .Add(x => x.EmptyText, "Gecikmiş kayıt yok."));

        Assert.Equal("Gecikmiş kayıt yok.", cut.Find(".empty").TextContent);
        Assert.Empty(cut.FindAll("table"));
    }
}
