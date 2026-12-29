using System.Text;
using Deque.AxeCore.Commons;
using Deque.AxeCore.Playwright;
using static Microsoft.Playwright.Assertions;

namespace KutuphaneOdunc.E2ETests;

// #50: sayfaların axe-core ile otomatik erişilebilirlik taraması.
// Chrome'daki Lighthouse'un Accessibility bölümü de axe-core kurallarını kullanıyor; bu testler aynı kontrolü her PR'da yapıyor.
public class ErisilebilirlikTestleri : E2ETest
{
    public ErisilebilirlikTestleri(AppFixture app) : base(app) { }

    // Sadece WCAG 2.0 ve 2.1'in A ve AA kuralları. axe'nin "best practice" kuralları WCAG şartı değil.
    private static readonly AxeRunOptions WcagKurallari = new()
    {
        RunOnly = new RunOnlyOptions
        {
            Type = "tag",
            Values = new List<string> { "wcag2a", "wcag2aa", "wcag21a", "wcag21aa" }
        }
    };

    private async Task TaraAsync()
    {
        // Bildirim 0,2 sn'lik bir geçişle (opacity 0 → 1) ekrana giriyor. Geçişin ortasında taranırsa yazı yarı saydam
        // olduğu için kontrast düşük ölçülüyor. Kullanıcının gördüğü durağan hal taransın diye animasyonların bitmesi bekleniyor.
        await Page.WaitForFunctionAsync("() => document.getAnimations().every(a => a.playState !== 'running')");

        var sonuc = await Page.RunAxe(WcagKurallari);

        if (sonuc.Violations.Length == 0)
            return;

        // Test başarısız olursa hangi kuralın, nerede bozulduğu mesajda görünsün.
        var mesaj = new StringBuilder($"{Page.Url} sayfasında {sonuc.Violations.Length} erişilebilirlik ihlali:");
        foreach (var ihlal in sonuc.Violations)
        {
            mesaj.AppendLine().Append($"- {ihlal.Id} ({ihlal.Impact}): {ihlal.Help}");
            foreach (var eleman in ihlal.Nodes)
                mesaj.AppendLine().Append($"    {eleman.Target}");
        }
        Assert.Fail(mesaj.ToString());
    }

    [Fact]
    public async Task Kitaplar_sayfasi_WCAG_ihlali_icermemeli()
    {
        await GitAsync("/books");

        await TaraAsync();
    }

    [Fact]
    public async Task Kitap_detayi_form_acikken_WCAG_ihlali_icermemeli()
    {
        await FormuAcAsync("B001");
        await Expect(Page.Locator("form.borrow-form, .borrow-form form")).ToHaveCountAsync(1);

        await TaraAsync();
    }

    [Fact]
    public async Task Kitap_detayi_hatali_form_ve_sonuc_kutusuyla_WCAG_ihlali_icermemeli()
    {
        // Hata mesajları ve başarı kutusu da renk ve etiket açısından taransın.
        await FormuAcAsync("B001");
        await FormuGonderAsync();
        await Expect(Page.Locator(".validation-message")).ToHaveCountAsync(1);
        await TaraAsync();

        await FormuOnaylaAsync();
        await FormuGonderAsync();
        await Expect(Page.Locator(".result")).ToBeVisibleAsync();
        await TaraAsync();
    }

    [Fact]
    public async Task Odunc_kayitlari_ve_kayit_detayi_WCAG_ihlali_icermemeli()
    {
        await GitAsync("/my-loans");
        await Expect(Page.Locator(".loan-status")).ToHaveCountAsync(2);
        await TaraAsync();

        await GitAsync($"/my-loans/{Kod(101)}");
        await Expect(Page.Locator(".loan-status")).ToBeVisibleAsync();
        await TaraAsync();

        await GitAsync($"/my-loans/{Kod(103)}"); // uye2'nin kaydı
        await Expect(Page.Locator(".no-loan")).ToBeVisibleAsync();
        await TaraAsync();
    }

    [Fact]
    public async Task Katalog_yonetimi_hatali_form_acikken_WCAG_ihlali_icermemeli()
    {
        await GirisYapAsync(Page, GorevliEposta);
        await GitAsync("/staff/books");
        await Page.Locator(".new-book").ClickAsync();
        await Page.Locator(".save-button").ClickAsync();
        await Expect(Page.Locator(".validation-message")).ToHaveCountAsync(4);

        await TaraAsync();
    }

    [Fact]
    public async Task Bildirim_gorunurken_WCAG_ihlali_icermemeli()
    {
        await OduncAlAsync("B004");
        await Expect(Page.Locator(".toast-item")).ToBeVisibleAsync();

        await TaraAsync();
    }

    [Fact]
    public async Task Bulunamayan_sayfa_WCAG_ihlali_icermemeli()
    {
        await GitAsync("/bu-sayfa-yok");
        await Expect(Page.Locator("h1")).ToHaveTextAsync("Sayfa bulunamadı");

        await TaraAsync();
    }

    [Fact]
    public async Task Bulunamayan_kitap_WCAG_ihlali_icermemeli()
    {
        await GitAsync("/books/B999");
        await Expect(Page.Locator("h1")).ToHaveTextAsync("Kitap bulunamadı");

        await TaraAsync();
    }

    // #88: final sayfaları

    [Fact]
    public async Task Odunc_yonetimi_onay_sorusu_ve_sonucla_WCAG_ihlali_icermemeli()
    {
        await GirisYapAsync(Page, GorevliEposta);
        await GitAsync("/staff/loans");
        await TaraAsync();

        await Page.Locator(".view-all").ClickAsync();
        await Page.Locator(".return-button").First.ClickAsync();
        await Expect(Page.Locator(".confirm")).ToBeVisibleAsync();
        await TaraAsync();

        await Page.Locator(".confirm-yes").ClickAsync();
        await Expect(Page.Locator(".feedback")).ToBeVisibleAsync();
        await TaraAsync();
    }

    [Fact]
    public async Task Giris_sayfasi_hatali_girisle_WCAG_ihlali_icermemeli()
    {
        await Page.Context.ClearCookiesAsync();
        await Page.GotoAsync("/Account/Login");
        await TaraAsync();

        await Page.Locator("#login-email").FillAsync(UyeEposta);
        await Page.Locator("#login-password").FillAsync("yanlis-sifre");
        await Page.Locator("main form button[type=submit]").ClickAsync();
        await Expect(Page.Locator("main .alert-danger, main [role=alert]").First).ToBeVisibleAsync();
        await TaraAsync();
    }

    // #89: hesap sayfaları

    [Fact]
    public async Task Kayit_sayfasi_hatali_formla_WCAG_ihlali_icermemeli()
    {
        await Page.Context.ClearCookiesAsync();
        await Page.GotoAsync("/Account/Register");
        await TaraAsync();

        await Page.Locator("main form button[type=submit]").ClickAsync();
        await Expect(Page.Locator("main form .text-danger").First).ToBeVisibleAsync();
        await TaraAsync();
    }

    [Theory]
    [InlineData("/Account/Manage", "#manage-fullname")]
    [InlineData("/Account/Manage/ChangePassword", "#old-password")]
    public async Task Hesabim_sayfalari_hatali_formla_WCAG_ihlali_icermemeli(string adres, string zorunluAlan)
    {
        await Page.GotoAsync(adres);
        await TaraAsync();

        await Page.Locator(zorunluAlan).FillAsync("");
        await Page.Locator("main form button[type=submit]").ClickAsync();
        await Expect(Page.Locator("main form .text-danger").First).ToBeVisibleAsync();
        await TaraAsync();
    }
}
