using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace KutuphaneOdunc.E2ETests;

// /my-loans ve /my-loans/{kod}: örnek verideki kayıtlarla (KutuphaneOdunc/Data/SeedData.cs).
// 101 ve 102 uye1'in, 103 ve 104 uye2'nin. Veritabanı bütün testlerde ortak: 102'yi sadece buradaki
// uzatma testi, 104'ü sadece KlavyeTestleri değiştiriyor.
public class OduncKayitlariTestleri : E2ETest
{
    public OduncKayitlariTestleri(AppFixture app) : base(app) { }

    private const string Kitap101 = "Veri Yapıları ve Algoritmalar";
    private const string Kitap102 = "Rüzgârın Getirdiği Mektuplar";

    private static ILocator TeslimTarihi(ILocator kart) => kart.Locator(".facts dd").Nth(2);

    [Fact]
    public async Task Uye_sadece_kendi_kayitlarini_gormeli()
    {
        await GitAsync("/my-loans");

        await Expect(KayitKarti(Kod(101)).Locator(".badge-state")).ToHaveTextAsync("Gecikmiş");
        await Expect(KayitKarti(Kod(102)).Locator(".badge-state")).ToHaveTextAsync("Aktif");
        await Expect(KayitKarti(Kod(103))).ToHaveCountAsync(0);
        await Expect(KayitKarti(Kod(104))).ToHaveCountAsync(0);

        var ozet = Page.Locator(".loan-summary");
        await Expect(ozet.Locator(".active .count")).ToHaveTextAsync("1");
        await Expect(ozet.Locator(".overdue .count")).ToHaveTextAsync("1");
        await Expect(ozet.Locator(".returned .count")).ToHaveTextAsync("0");
    }

    [Fact]
    public async Task Gecikmis_kayit_uzatilamamali_ve_iade_butonu_olmamali()
    {
        await GitAsync("/my-loans");
        var kart = KayitKarti(Kitap101);

        await Expect(kart.Locator(".remaining")).ToHaveTextAsync("6 gün gecikti");
        await Expect(kart.Locator(".extend-button")).ToBeDisabledAsync();
        await Expect(kart.Locator(".extend-reason")).ToHaveTextAsync("Gecikmiş kayıt uzatılamaz.");
        await Expect(kart.GetByRole(AriaRole.Button, new() { Name = "İade" })).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task Sure_bir_kez_7_gun_uzatilabilmeli_ve_yenileyince_kalmali()
    {
        await GitAsync("/my-loans");
        var kart = KayitKarti(Kitap102);
        await Expect(TeslimTarihi(kart)).ToHaveTextAsync(Tarih(Bugun.AddDays(9)));

        await kart.Locator(".extend-button").ClickAsync();

        await Expect(Page.Locator(".feedback")).ToContainTextAsync("7 gün uzatıldı");
        await Expect(TeslimTarihi(kart)).ToHaveTextAsync(Tarih(Bugun.AddDays(16)));

        await YenileAsync();
        await Expect(TeslimTarihi(kart)).ToHaveTextAsync(Tarih(Bugun.AddDays(16)));
        await Expect(kart.Locator(".badge-extended")).ToHaveTextAsync("Uzatıldı");
        await Expect(kart.Locator(".extend-button")).ToBeDisabledAsync();
    }

    // Kabul senaryosu "Kayıt erişimi".
    [Fact]
    public async Task Baska_uye_kaydi_acamamali_ve_kayit_degismemeli()
    {
        await GitAsync($"/my-loans/{Kod(102)}");
        var once = await TeslimTarihi(KayitKarti(Kitap102)).TextContentAsync();

        await GirisYapAsync(Page, Uye2Eposta);
        await GitAsync($"/my-loans/{Kod(102)}");

        await Expect(Page.GetByRole(AriaRole.Alert)).ToHaveTextAsync("Bu kayda erişim yetkiniz yok.");
        await Expect(Page.Locator(".loan-status")).ToHaveCountAsync(0);
        await Expect(Page.Locator("body")).Not.ToContainTextAsync(Kitap102);

        await GirisYapAsync(Page, UyeEposta);
        await GitAsync($"/my-loans/{Kod(102)}");
        await Expect(TeslimTarihi(KayitKarti(Kitap102))).ToHaveTextAsync(once!);
    }

    [Fact]
    public async Task Karttaki_kitap_adi_kaydin_sayfasini_acmali()
    {
        await GitAsync("/my-loans");

        await KayitKarti(Kitap101).Locator("h3 a").ClickAsync();

        await Expect(Page).ToHaveURLAsync(new System.Text.RegularExpressions.Regex($"/my-loans/{Kod(101)}$"));
        await Expect(Page.Locator("h1")).ToHaveTextAsync("Ödünç Kaydı");
        await Expect(KayitKarti(Kitap101).Locator(".code")).ToHaveTextAsync(Kod(101));
    }

    [Fact]
    public async Task Olmayan_kayitta_bulunamadi_mesaji_gorunmeli()
    {
        await GitAsync($"/my-loans/{Kod(999)}");

        await Expect(Page.GetByRole(AriaRole.Alert)).ToHaveTextAsync("Kayıt bulunamadı.");
    }

    [Fact]
    public async Task Takvime_ekle_teslim_gunuyle_dosya_indirmeli()
    {
        await GitAsync("/my-loans");

        var indirme = await Page.RunAndWaitForDownloadAsync(() =>
            KayitKarti(Kitap101).Locator(".calendar-button").ClickAsync());

        Assert.Equal($"{Kod(101)}.ics", indirme.SuggestedFilename);
        var icerik = await File.ReadAllTextAsync((await indirme.PathAsync())!);
        Assert.Contains($"SUMMARY:Kitap iadesi: {Kitap101}", icerik);
        Assert.Contains($"DTSTART;VALUE=DATE:{Bugun.AddDays(-6):yyyyMMdd}", icerik);
    }

    // #69: özet kutuları telefonda 2+1 diziliyordu.
    [Fact]
    public async Task Telefonda_uc_ozet_kutusu_ayni_satirda_olmali()
    {
        await Page.SetViewportSizeAsync(390, 844);
        await GitAsync("/my-loans");

        var kutular = Page.Locator(".loan-summary .summary-box");
        await Expect(kutular).ToHaveCountAsync(3);

        var ustler = new List<float>();
        for (var i = 0; i < 3; i++)
            ustler.Add((await kutular.Nth(i).BoundingBoxAsync())!.Y);

        Assert.All(ustler, y => Assert.Equal(ustler[0], y));
    }
}

public class GorevliKayitDetayTestleri : E2ETest
{
    public GorevliKayitDetayTestleri(AppFixture app) : base(app) { }

    protected override string? Hesap => GorevliEposta;

    [Fact]
    public async Task Gorevli_uyenin_kaydini_salt_okunur_acabilmeli()
    {
        await GitAsync($"/my-loans/{Kod(101)}");

        await Expect(Page.Locator(".borrower")).ToHaveTextAsync("Ödünç alan: Deniz Yılmaz (uye1@kutuphane.test)");
        await Expect(Page.Locator(".extend-button")).ToHaveCountAsync(0);
    }
}
