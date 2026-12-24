using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace KutuphaneOdunc.E2ETests;

// #88: final sayfalarının akışları sadece klavyeyle (KlavyeTestleri'nin devamı).
// Giriş, görevlinin iadesi ve katalog formu, üyenin kayıt detayında uzatma.
public class GorevliVeHesapKlavyeTestleri : E2ETest
{
    public GorevliVeHesapKlavyeTestleri(AppFixture app) : base(app) { }

    protected override string? Hesap => null;

    private static async Task TabIleGitAsync(IPage page, ILocator hedef, int enFazla = 60)
    {
        for (var i = 0; i < enFazla; i++)
        {
            if (await hedef.EvaluateAsync<bool>("e => e === document.activeElement"))
                return;
            await page.Keyboard.PressAsync("Tab");
        }
        Assert.Fail($"{hedef} elemanına {enFazla} Tab basışında ulaşılamadı.");
    }

    [Fact]
    public async Task Giris_klavyeyle_yapilmali()
    {
        await Page.GotoAsync("/Account/Login");

        await TabIleGitAsync(Page, Page.Locator("#login-email"));
        await Page.Keyboard.TypeAsync(UyeEposta);
        await Page.Keyboard.PressAsync("Tab");
        await Expect(Page.Locator("#login-password")).ToBeFocusedAsync();
        await Page.Keyboard.TypeAsync(DenemeSifresi);
        await Page.Keyboard.PressAsync("Enter");

        await Expect(Page.Locator(".nav-user .user-name")).ToHaveTextAsync("Deniz Yılmaz");
    }

    [Fact]
    public async Task Iade_klavyeyle_vazgecilip_onaylanmali()
    {
        var page = await YeniOturumAsync(GorevliEposta);
        await GitAsync(page, "/staff/loans");
        var buton = page.Locator(".loan-row").Filter(new() { HasText = Kod(101) }).Locator(".return-button");

        await TabIleGitAsync(page, buton);
        await page.Keyboard.PressAsync("Enter");
        await Expect(page.Locator(".confirm")).ToBeFocusedAsync();

        // Soru → Evet → Vazgeç. Vazgeç'ten sonra odak aynı satırın butonuna döner.
        await page.Keyboard.PressAsync("Tab");
        await Expect(page.Locator(".confirm-yes")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Tab");
        await Expect(page.Locator(".confirm-no")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Enter");
        await Expect(buton).ToBeFocusedAsync();

        // Odak her adımda taşınmış olmalı; taşınmadan basılan Tab başka bir elemana giderdi.
        await page.Keyboard.PressAsync("Enter");
        await Expect(page.Locator(".confirm")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Tab");
        await Expect(page.Locator(".confirm-yes")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Space");

        await Expect(page.Locator(".feedback")).ToBeFocusedAsync();
        await Expect(page.Locator(".feedback")).ToContainTextAsync("İade alındı.");
    }

    [Fact]
    public async Task Katalog_formu_klavyeyle_acilip_kapatilmali()
    {
        var page = await YeniOturumAsync(GorevliEposta);
        await GitAsync(page, "/staff/books");
        var yeniKitap = page.Locator(".new-book");

        await TabIleGitAsync(page, yeniKitap);
        await page.Keyboard.PressAsync("Enter");
        await Expect(page.Locator(".edit-area :focus")).ToHaveCountAsync(1);

        await TabIleGitAsync(page, page.Locator(".cancel-button"));
        await page.Keyboard.PressAsync("Enter");
        await Expect(page.Locator(".edit-area")).ToHaveCountAsync(0);
        await Expect(yeniKitap).ToBeFocusedAsync();
    }

    [Fact]
    public async Task Kayit_detayinda_sure_klavyeyle_uzatilmali()
    {
        var page = await YeniOturumAsync(UyeEposta);
        await GitAsync(page, $"/my-loans/{Kod(102)}");
        var teslim = page.Locator(".loan-status .facts dd").Nth(2);
        await Expect(teslim).ToHaveTextAsync(Tarih(Bugun.AddDays(9)));

        await TabIleGitAsync(page, page.Locator(".extend-button"));
        await page.Keyboard.PressAsync("Enter");

        await Expect(teslim).ToHaveTextAsync(Tarih(Bugun.AddDays(16)));
        await Expect(page.Locator(".extend-button")).ToBeDisabledAsync();
    }
}
