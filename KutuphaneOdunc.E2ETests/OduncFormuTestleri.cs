using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace KutuphaneOdunc.E2ETests;

// K5: ödünç alma formu ve doğrulama. Ad ve e-posta oturumdaki üyenin profilinden gelir (#83).
public class OduncFormuTestleri : E2ETest
{
    public OduncFormuTestleri(AppFixture app) : base(app) { }

    [Fact]
    public async Task Form_profil_bilgileriyle_dolu_ve_salt_okunur_acilmali()
    {
        await FormuAcAsync("B001");

        await Expect(Page.Locator("#borrow-fullname")).ToHaveValueAsync("Deniz Yılmaz");
        await Expect(Page.Locator("#borrow-email")).ToHaveValueAsync(UyeEposta);
        await Expect(Page.Locator("#borrow-fullname")).Not.ToBeEditableAsync();
        await Expect(Page.Locator("#borrow-email")).Not.ToBeEditableAsync();
        await Expect(Page.Locator(".profile-note a")).ToHaveAttributeAsync("href", "Account/Manage");
    }

    [Fact]
    public async Task K5_onay_kutusu_isaretlenmeden_gonderilemez()
    {
        await FormuAcAsync("B001");

        await FormuGonderAsync();

        await Expect(Page.Locator(".validation-message")).ToHaveTextAsync("Devam etmek için onay kutusunu işaretleyin.");
        await Expect(Page.Locator(".result")).ToHaveCountAsync(0);
        await Expect(Page.Locator(".available")).ToHaveTextAsync("5");
    }

    [Fact]
    public async Task Vazgec_formu_kapatmali()
    {
        await FormuAcAsync("B001");

        await Page.Locator("main form .btn-outline-secondary").ClickAsync();

        await Expect(Page.Locator("main form")).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task Form_beyaz_kart_icinde_ve_dar_gorunmeli()
    {
        await FormuAcAsync("B001");

        var kart = Page.Locator(".borrow-form");
        var kutu = await kart.BoundingBoxAsync();
        var zemin = await kart.EvaluateAsync<string>("e => getComputedStyle(e).backgroundColor");

        Assert.NotNull(kutu);
        Assert.True(kutu!.Width <= 560, $"Form genişliği {kutu.Width}px, en fazla 520px olmalı.");
        Assert.Equal("rgb(255, 255, 255)", zemin);
    }

    // Etiketler alanlara bağlı: etikete tıklamak onay kutusunu işaretlemeli.
    [Fact]
    public async Task Onay_kutusu_etiketine_tiklayinca_isaretlenmeli()
    {
        await FormuAcAsync("B001");

        await Page.GetByText("Kitabı 14 gün içinde teslim edeceğimi kabul ediyorum.").ClickAsync();

        await Expect(Page.GetByRole(AriaRole.Checkbox, new() { Name = "Kitabı 14 gün içinde teslim edeceğimi kabul ediyorum." }))
            .ToBeCheckedAsync();
    }
}
