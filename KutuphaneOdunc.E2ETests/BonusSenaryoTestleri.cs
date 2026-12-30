using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace KutuphaneOdunc.E2ETests;

// #50, #87: ödevin ötesinde eklediğimiz özelliklerin birlikte çalıştığını gösteren uçtan uca senaryo.
// Adımlar tek test; bir adım başarısız olursa hata mesajı hangi adım olduğunu söyler.
public class BonusSenaryoTestleri : E2ETest
{
    public BonusSenaryoTestleri(AppFixture app) : base(app) { }

    private const string KitapId = "B001";
    private const string Kitap = "Yazılım Tasarımına Giriş";

    private ILocator Rozet => Page.Locator("nav a[href='my-loans'] .loan-badge");
    private ILocator Ozet(string tur) => Page.Locator($".loan-summary .summary-box.{tur} .count");

    // Adım başarısız olursa hangi adımda kalındığı test çıktısında görünsün.
    private static async Task Adim(string ad, Func<Task> adim)
    {
        try
        {
            await adim();
        }
        catch (Exception ex)
        {
            throw new Exception($"Adım başarısız: {ad}{Environment.NewLine}{ex.Message}", ex);
        }
    }

    [Fact]
    public async Task Bonus_ozellikler_uctan_uca_birlikte_calismali()
    {
        await Adim("1. uye1 menüde → baş harfler ve gecikme yüzünden kırmızı rozet", async () =>
        {
            await GitAsync("/books");

            await Expect(Page.Locator(".nav-user .avatar")).ToHaveTextAsync("DY");
            await Expect(Rozet).ToHaveTextAsync("2");
            await Expect(Rozet).ToHaveClassAsync(new System.Text.RegularExpressions.Regex("overdue"));
        });

        await Adim("2. Kitap ödünç al → form hesaptan dolu, bildirim, sayfa yenilenmeden rozet 3", async () =>
        {
            await FormuAcAsync(KitapId);
            await Expect(Page.Locator("#borrow-fullname")).ToHaveValueAsync("Deniz Yılmaz");
            await FormuOnaylaAsync();
            await FormuGonderAsync();

            await Expect(Page.Locator(".toast-item.success .toast-text")).ToContainTextAsync("Kitap ödünç alındı.");
            await Expect(Rozet).ToHaveTextAsync("3");
        });

        await Adim("3. Benzer kitaplar → aynı kategoriden başka bir kitap açılıyor", async () =>
        {
            var benzer = Page.Locator(".similar-books .book-card").First;
            var baslik = (await benzer.Locator(".title").TextContentAsync())!;
            await benzer.ClickAsync();

            await Expect(Page.Locator("h1")).ToHaveTextAsync(baslik);
        });

        await Adim("4. Ödünç kayıtlarım → özet ve takvim dosyası", async () =>
        {
            await GitAsync("/my-loans");
            await Expect(Ozet("active")).ToHaveTextAsync("2");
            await Expect(Ozet("overdue")).ToHaveTextAsync("1");

            var indirme = await Page.RunAndWaitForDownloadAsync(() =>
                KayitKarti(Kitap).Locator(".calendar-button").ClickAsync());
            var icerik = await File.ReadAllTextAsync((await indirme.PathAsync())!);
            Assert.Contains($"DTSTART;VALUE=DATE:{Bugun.AddDays(14):yyyyMMdd}", icerik);
            Assert.Contains(Kitap, icerik);
        });

        await Adim("5. Sıralama → ada göre Z → A", async () =>
        {
            await GitAsync("/books");
            var ilkKitap = Page.Locator(".book-card .title").First;
            var once = await ilkKitap.TextContentAsync();

            await Page.Locator("#book-sort").SelectOptionAsync("title-desc");

            await Expect(ilkKitap).Not.ToHaveTextAsync(once!);
        });
    }

    [Fact]
    public async Task Eski_profil_adresi_hesap_sayfasina_yonlenmeli()
    {
        await Page.GotoAsync("/profile");

        await Expect(Page).ToHaveURLAsync(new System.Text.RegularExpressions.Regex("/Account/Manage$"));
        await Expect(Page.Locator("#manage-fullname")).ToHaveValueAsync("Deniz Yılmaz");
    }
}
