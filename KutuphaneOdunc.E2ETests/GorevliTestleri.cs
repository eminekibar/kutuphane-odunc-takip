using System.Text.RegularExpressions;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace KutuphaneOdunc.E2ETests;

// /staff/loans (#85). Sınıf temiz veritabanıyla başlıyor (bkz. E2ETest). Örnek veride tek gecikmiş kayıt 101;
// onu değiştiren tek test "İade ve gecikme" senaryosu. Diğer testler 102 ve 104'ü kullanıyor.
public class GorevliTestleri : E2ETest
{
    public GorevliTestleri(AppFixture app) : base(app) { }

    protected override string? Hesap => GorevliEposta;

    private static ILocator Satir(IPage page, string kod) =>
        page.Locator(".loan-row").Filter(new() { Has = page.Locator(".code", new() { HasTextString = kod }) });

    private ILocator Satir(string kod) => Satir(Page, kod);

    private ILocator MenuRozeti => Page.Locator("nav a[href='staff/loans'] .loan-badge");

    private static async Task ButunKayitlardaAraAsync(IPage page, string arama)
    {
        await page.Locator(".view-all").ClickAsync();
        await page.Locator("#loan-search").FillAsync(arama);
    }

    private static async Task IadeEtAsync(IPage page, string kod)
    {
        await Satir(page, kod).Locator(".return-button").ClickAsync();
        await Expect(page.Locator(".confirm-text")).ToHaveTextAsync($"{kod} kodlu kaydın iadesini onaylıyor musunuz?");
        await page.Locator(".confirm-yes").ClickAsync();
    }

    // Kabul senaryosu "İade ve gecikme": görevli gecikmiş kaydı görür, iadeyi onaylar, kayıt gecikenlerden
    // kalkar ve kitabın kopya sayısı bir artar.
    [Fact]
    public async Task Gecikmis_kayit_iade_edilince_listeden_kalkmali_ve_kopya_artmali()
    {
        await GitAsync("/books/B003");
        await Expect(Page.Locator(".facts dd").Last).ToHaveTextAsync("3");
        await Expect(MenuRozeti).ToHaveTextAsync("1");

        await GitAsync("/staff/loans");
        await Expect(Page.Locator(".view-overdue")).ToHaveAttributeAsync("aria-pressed", "true");
        var satir = Satir(Kod(101));
        await Expect(satir.Locator(".book-title")).ToHaveTextAsync("Veri Yapıları ve Algoritmalar");
        await Expect(satir.Locator(".member-name")).ToHaveTextAsync("Deniz Yılmaz");
        await Expect(satir.Locator(".due")).ToHaveTextAsync(Tarih(Bugun.AddDays(-6)));
        await Expect(satir.Locator(".overdue-days")).ToHaveTextAsync("6 gün gecikti");

        await IadeEtAsync(Page, Kod(101));

        await Expect(Page.Locator(".feedback")).ToHaveTextAsync(
            "İade alındı. Veri Yapıları ve Algoritmalar için kullanılabilir kopya: 4.");
        await Expect(Page.Locator(".toast-item")).ToContainTextAsync("İade alındı.");
        await Expect(Page.Locator(".empty")).ToHaveTextAsync("Gecikmiş kayıt yok.");
        await Expect(Page.Locator(".feedback")).ToBeFocusedAsync();

        // Bütün kayıtlarda iade edildi olarak, iade tarihiyle görünüyor; butonu yok.
        await ButunKayitlardaAraAsync(Page, Kod(101));
        await Expect(satir.Locator(".state-text")).ToHaveTextAsync("İade edildi");
        await Expect(satir.Locator(".returned-at")).ToHaveTextAsync(Tarih(Bugun));
        await Expect(satir.Locator(".return-button")).ToHaveCountAsync(0);

        // Kopya sayısı veritabanında arttı, menüdeki gecikme rozeti kalktı.
        await GitAsync("/books/B003");
        await Expect(Page.Locator(".facts dd").Last).ToHaveTextAsync("4");
        await Expect(MenuRozeti).ToHaveCountAsync(0);
    }

    // İki sekmede aynı kayıt: ikinci onay kopya sayısını değiştirmemeli (#82).
    [Fact]
    public async Task Ayni_kayit_iki_sekmede_iade_edilince_ikincisi_reddedilmeli()
    {
        var ikinci = await Page.Context.NewPageAsync();
        await GitAsync("/staff/loans");
        await ButunKayitlardaAraAsync(Page, Kod(102));
        await ikinci.GotoAsync("/staff/loans");
        await ButunKayitlardaAraAsync(ikinci, Kod(102));
        await Expect(Satir(ikinci, Kod(102)).Locator(".return-button")).ToBeVisibleAsync();

        await IadeEtAsync(Page, Kod(102));
        await Expect(Page.Locator(".feedback")).ToHaveTextAsync(
            "İade alındı. Rüzgârın Getirdiği Mektuplar için kullanılabilir kopya: 5.");

        // İkinci sekme eski listeyi gösteriyor; buton hâlâ orada.
        await IadeEtAsync(ikinci, Kod(102));
        await Expect(ikinci.Locator(".feedback[role=alert]")).ToHaveTextAsync(
            "Bu kayıt zaten iade edilmiş; kopya sayısı değişmedi.");
        await Expect(Satir(ikinci, Kod(102)).Locator(".state-text")).ToHaveTextAsync("İade edildi");

        await GitAsync("/books/B009");
        await Expect(Page.Locator(".facts dd").Last).ToHaveTextAsync("5");
        await ikinci.CloseAsync();
    }

    [Fact]
    public async Task Vazgec_denince_kayit_degismemeli()
    {
        await GitAsync("/staff/loans");
        await ButunKayitlardaAraAsync(Page, Kod(104));

        await Satir(Kod(104)).Locator(".return-button").ClickAsync();
        await Expect(Page.Locator(".confirm")).ToBeFocusedAsync();
        await Page.Locator(".confirm-no").ClickAsync();

        await Expect(Satir(Kod(104)).Locator(".return-button")).ToBeFocusedAsync();
        await YenileAsync();
        await ButunKayitlardaAraAsync(Page, Kod(104));
        await Expect(Satir(Kod(104)).Locator(".state-text")).ToHaveTextAsync("Aktif");
    }

    [Fact]
    public async Task Butun_kayitlar_durum_ve_aramayla_suzulmeli()
    {
        await GitAsync("/staff/loans");
        await Page.Locator(".view-all").ClickAsync();
        await Expect(Page.Locator(".loan-row")).Not.ToHaveCountAsync(0);

        // Uzatılıp iade edilmiş 103 her zaman "İade edildi" süzgecinde.
        await Page.Locator("#loan-state").SelectOptionAsync("Returned");
        await Expect(Satir(Kod(103))).ToBeVisibleAsync();
        await Expect(Satir(Kod(104))).ToHaveCountAsync(0);

        await Page.Locator("#loan-state").SelectOptionAsync("");
        await Page.Locator("#loan-search").FillAsync("düşünmenin");
        await Expect(Page.Locator(".loan-row .code")).ToHaveTextAsync([Kod(104)]);

        await Page.Locator("#loan-search").FillAsync("CAN AYDIN");
        await Expect(Satir(Kod(103))).ToBeVisibleAsync();
        await Expect(Satir(Kod(104))).ToBeVisibleAsync();
        await Expect(Page.Locator(".result-count")).ToHaveTextAsync(new Regex(@"^\d+ kayıt listeleniyor$"));

        await Page.Locator("#loan-search").FillAsync("böyle bir kayıt yok");
        await Expect(Page.Locator(".empty")).ToHaveTextAsync("Aramaya uyan kayıt yok.");
    }

    [Fact]
    public async Task Telefonda_kayitlar_kart_olarak_gorunmeli()
    {
        await Page.SetViewportSizeAsync(375, 812);
        await GitAsync("/staff/loans");
        await ButunKayitlardaAraAsync(Page, Kod(104));

        await Expect(Page.Locator(".staff-loans thead")).ToBeHiddenAsync();
        var satir = Satir(Kod(104));
        await Expect(satir).ToHaveCSSAsync("display", "block");
        await Expect(satir.Locator(".return-button")).ToBeVisibleAsync();

        // Sayfa yatay kaymamalı.
        var tasma = await Page.EvaluateAsync<bool>("document.documentElement.scrollWidth > window.innerWidth");
        Assert.False(tasma);
    }
}
