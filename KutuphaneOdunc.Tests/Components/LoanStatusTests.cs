using Bunit;
using KutuphaneOdunc.Components.Shared;
using KutuphaneOdunc.Models;
using KutuphaneOdunc.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;

namespace KutuphaneOdunc.Tests.Components;

public class LoanStatusTests : BunitContext
{
    // "Takvime ekle" (#47) dosyanın oluşturulma anını TimeProvider'dan alıyor.
    public LoanStatusTests()
    {
        Services.AddSingleton<TimeProvider>(new FixedTimeProvider(new DateTime(2026, 11, 10, 9, 30, 0)));
    }

    // Ödünç 1 Kasım, son teslim 15 Kasım.
    private static readonly DateTime BorrowedAt = new(2026, 11, 1);
    private static readonly DateTime DueAt = new(2026, 11, 15);

    private static readonly DateTime AktifGun = new(2026, 11, 10);
    private static readonly DateTime GecikmisGun = new(2026, 11, 18);

    private static LoanView OrnekKayit(DateTime? iadeTarihi = null, bool uzatildi = false) => new(
        "LIB-2026-101", "B001", "Yazılım Tasarımına Giriş", "Ayşe Yılmaz", "ayse@ornek.com",
        BorrowedAt, DueAt, uzatildi, iadeTarihi);

    private IRenderedComponent<LoanStatus> Ciz(LoanView kayit, DateTime bugun,
        Action<string>? onExtend = null) =>
        Render<LoanStatus>(p => p
            .Add(x => x.Loan, kayit)
            .Add(x => x.Today, bugun)
            .Add(x => x.OnExtend, onExtend ?? (_ => { })));

    private static bool Pasif(IRenderedComponent<LoanStatus> cut, string selector) =>
        cut.Find(selector).HasAttribute("disabled");

    [Fact]
    public void Kitap_adi_kod_ve_tarihler_gosterilmeli()
    {
        var cut = Ciz(OrnekKayit(), AktifGun);

        var bilgiler = cut.FindAll(".facts dd").Select(d => d.TextContent.Trim()).ToList();
        Assert.Equal("Yazılım Tasarımına Giriş", cut.Find("h3").TextContent.Trim());
        Assert.Equal(new[] { "LIB-2026-101", "01.11.2026", "15.11.2026", "5 gün" }, bilgiler);
    }

    // Etiketler

    [Fact]
    public void Aktif_kayitta_Aktif_etiketi_gorunmeli()
    {
        var cut = Ciz(OrnekKayit(), AktifGun);

        Assert.Equal("Aktif", cut.Find(".badge-state").TextContent);
        Assert.Contains("active", cut.Find(".loan-status").ClassList);
    }

    [Fact]
    public void Gecikmis_kayitta_Gecikmis_etiketi_ve_gecikme_gunu_gorunmeli()
    {
        var cut = Ciz(OrnekKayit(), GecikmisGun);

        Assert.Equal("Gecikmiş", cut.Find(".badge-state").TextContent);
        Assert.Contains("overdue", cut.Find(".loan-status").ClassList);
        Assert.Equal("3 gün gecikti", cut.Find(".remaining").TextContent);
    }

    [Fact]
    public void Iade_edilmis_kayitta_Iade_edildi_etiketi_ve_iade_tarihi_gorunmeli()
    {
        var cut = Ciz(OrnekKayit(iadeTarihi: new DateTime(2026, 11, 8)), AktifGun);

        Assert.Equal("İade edildi", cut.Find(".badge-state").TextContent);
        Assert.Contains("returned", cut.Find(".loan-status").ClassList);
        Assert.Contains("08.11.2026", cut.Find(".facts").TextContent);
        Assert.Empty(cut.FindAll(".remaining"));
    }

    [Fact]
    public void Son_teslim_gunu_Bugun_son_gun_yazmali()
    {
        var cut = Ciz(OrnekKayit(), DueAt);

        Assert.Equal("Aktif", cut.Find(".badge-state").TextContent);
        Assert.Equal("Bugün son gün", cut.Find(".remaining").TextContent);
    }

    // Teslimi yaklaşıyor

    [Theory]
    [InlineData(3, "3 gün kaldı")]
    [InlineData(1, "1 gün kaldı")]
    [InlineData(0, "Bugün son gün")]
    public void Teslimi_yaklasan_kayitta_etiket_ve_kalan_gun_yazisi_gorunmeli(int kalanGun, string beklenen)
    {
        var cut = Ciz(OrnekKayit(), DueAt.AddDays(-kalanGun));

        Assert.Equal("Aktif", cut.Find(".badge-state").TextContent);
        Assert.Equal("Teslimi yaklaşıyor", cut.Find(".badge-due-soon").TextContent);
        Assert.Contains("due-soon", cut.Find(".loan-status").ClassList);
        Assert.Equal(beklenen, cut.Find(".remaining").TextContent);
    }

    [Fact]
    public void Teslimine_4_gun_kalan_kayitta_yaklasiyor_etiketi_gorunmemeli()
    {
        var cut = Ciz(OrnekKayit(), DueAt.AddDays(-4));

        Assert.Empty(cut.FindAll(".badge-due-soon"));
        Assert.DoesNotContain("due-soon", cut.Find(".loan-status").ClassList);
        Assert.Equal("4 gün", cut.Find(".remaining").TextContent);
    }

    [Fact]
    public void Gecikmis_ve_iade_edilmis_kayitta_yaklasiyor_etiketi_gorunmemeli()
    {
        var gecikmis = Ciz(OrnekKayit(), GecikmisGun);
        var iadeEdilmis = Ciz(OrnekKayit(iadeTarihi: new DateTime(2026, 11, 12)), new DateTime(2026, 11, 14));

        Assert.Empty(gecikmis.FindAll(".badge-due-soon"));
        Assert.Empty(iadeEdilmis.FindAll(".badge-due-soon"));
    }

    [Fact]
    public void Uzatilmis_kayitta_Uzatildi_etiketi_gorunmeli()
    {
        var cut = Ciz(OrnekKayit(uzatildi: true), AktifGun);

        Assert.Equal("Uzatıldı", cut.Find(".badge-extended").TextContent);
    }

    [Fact]
    public void Uzatilmamis_kayitta_Uzatildi_etiketi_gorunmemeli()
    {
        var cut = Ciz(OrnekKayit(), AktifGun);

        Assert.Empty(cut.FindAll(".badge-extended"));
    }

    // Butonlar (K7, K9)

    [Fact]
    public void Aktif_ve_uzatilmamis_kayitta_uzat_butonu_aktif_olmali()
    {
        var cut = Ciz(OrnekKayit(), AktifGun);

        Assert.False(Pasif(cut, ".extend-button"));
        Assert.Empty(cut.FindAll(".extend-reason"));
    }

    // İadeyi görevli onaylıyor (#85); üyenin kartında iade butonu yok.
    [Fact]
    public void Iade_butonu_olmamali()
    {
        var cut = Ciz(OrnekKayit(), AktifGun);

        Assert.DoesNotContain(cut.FindAll("button"), b => b.TextContent.Contains("İade"));
    }

    [Fact]
    public void Uzatilmis_kayitta_uzat_butonu_pasif_olmali_ve_sebebi_yazmali()
    {
        var cut = Ciz(OrnekKayit(uzatildi: true), AktifGun);

        Assert.True(Pasif(cut, ".extend-button"));
        Assert.Equal("Süre bir kez uzatılabilir.", cut.Find(".extend-reason").TextContent);
    }

    [Fact]
    public void Gecikmis_kayitta_uzat_butonu_pasif_olmali_ve_sebebi_yazmali()
    {
        var cut = Ciz(OrnekKayit(), GecikmisGun);

        Assert.True(Pasif(cut, ".extend-button"));
        Assert.Equal("Gecikmiş kayıt uzatılamaz.", cut.Find(".extend-reason").TextContent);
    }

    [Fact]
    public void Iade_edilmis_kayitta_uzat_butonu_pasif_olmali_ve_sebebi_yazmali()
    {
        var cut = Ciz(OrnekKayit(iadeTarihi: new DateTime(2026, 11, 8)), AktifGun);

        Assert.True(Pasif(cut, ".extend-button"));
        Assert.Equal("İade edilmiş kayıt uzatılamaz.", cut.Find(".extend-reason").TextContent);
    }

    // Callback'ler

    [Fact]
    public void Uzat_butonu_OnExtend_i_kayit_koduyla_cagirmali()
    {
        string? gelenKod = null;
        var cut = Ciz(OrnekKayit(), AktifGun, onExtend: kod => gelenKod = kod);

        cut.Find(".extend-button").Click();

        Assert.Equal("LIB-2026-101", gelenKod);
    }

    // Ödünç alan kişi

    [Fact]
    public void Uyenin_kartinda_odunc_alan_satiri_olmamali()
    {
        Assert.Empty(Ciz(OrnekKayit(), AktifGun).FindAll(".borrower"));
    }

    [Fact]
    public void Gorevli_gorunumunde_odunc_alan_yazmali_ve_uzat_butonu_olmamali()
    {
        var cut = Render<LoanStatus>(p => p
            .Add(x => x.Loan, OrnekKayit())
            .Add(x => x.Today, AktifGun)
            .Add(x => x.StaffView, true));

        Assert.Equal("Ödünç alan: Ayşe Yılmaz (ayse@ornek.com)", cut.Find(".borrower").TextContent);
        Assert.Empty(cut.FindAll(".extend-button"));
        Assert.Empty(cut.FindAll(".extend-reason"));
    }

    [Fact]
    public void Detay_adresi_verilirse_kitap_adi_link_olmali()
    {
        var cut = Render<LoanStatus>(p => p
            .Add(x => x.Loan, OrnekKayit())
            .Add(x => x.Today, AktifGun)
            .Add(x => x.DetailHref, "my-loans/LIB-2026-101"));

        Assert.Equal("my-loans/LIB-2026-101", cut.Find("h3 a").GetAttribute("href"));
        Assert.Empty(Ciz(OrnekKayit(), AktifGun).FindAll("h3 a"));
    }

    [Fact]
    public void Butonlar_kitap_basligina_baglanmali()
    {
        var cut = Ciz(OrnekKayit(), AktifGun);

        Assert.Equal("loan-LIB-2026-101", cut.Find("h3").Id);
        Assert.Equal("loan-LIB-2026-101", cut.Find(".extend-button").GetAttribute("aria-describedby"));
        Assert.Equal("loan-LIB-2026-101", cut.Find(".calendar-button").GetAttribute("aria-describedby"));
    }

    // Takvime ekle (#47)

    [Fact]
    public void Iade_edilmemis_kayitta_Takvime_ekle_butonu_olmali()
    {
        Assert.NotNull(Ciz(OrnekKayit(), AktifGun).Find(".calendar-button"));
        Assert.NotNull(Ciz(OrnekKayit(), GecikmisGun).Find(".calendar-button"));
    }

    [Fact]
    public void Iade_edilmis_kayitta_Takvime_ekle_butonu_olmamali()
    {
        var cut = Ciz(OrnekKayit(iadeTarihi: new DateTime(2026, 11, 8)), AktifGun);

        Assert.Empty(cut.FindAll(".calendar-button"));
    }

    [Fact]
    public void Takvime_ekle_dosyayi_odunc_koduyla_indirmeli()
    {
        JSInterop.SetupVoid("kutuphane.downloadFile", _ => true).SetVoidResult();
        var cut = Ciz(OrnekKayit(), AktifGun);

        cut.Find(".calendar-button").Click();

        var cagri = JSInterop.VerifyInvoke("kutuphane.downloadFile");
        Assert.Equal("LIB-2026-101.ics", cagri.Arguments[0]);
        var icerik = (string)cagri.Arguments[1]!;
        Assert.Contains("DTSTART;VALUE=DATE:20261115", icerik);
        Assert.Contains("SUMMARY:Kitap iadesi: Yazılım Tasarımına Giriş", icerik);
        Assert.Equal("text/calendar;charset=utf-8", cagri.Arguments[2]);
    }

    [Fact]
    public void Sure_uzatildiktan_sonra_yeni_teslim_tarihiyle_indirilmeli()
    {
        JSInterop.SetupVoid("kutuphane.downloadFile", _ => true).SetVoidResult();
        var cut = Ciz(OrnekKayit(), AktifGun);

        // Sayfa uzatmadan sonra kartı güncel kayıtla yeniden çiziyor (#16).
        cut.Render(p => p.Add(x => x.Loan, OrnekKayit(uzatildi: true) with { DueAt = DueAt.AddDays(7) }));
        cut.Find(".calendar-button").Click();

        var icerik = (string)JSInterop.VerifyInvoke("kutuphane.downloadFile").Arguments[1]!;
        Assert.Contains("DTSTART;VALUE=DATE:20261122", icerik);
    }
}
