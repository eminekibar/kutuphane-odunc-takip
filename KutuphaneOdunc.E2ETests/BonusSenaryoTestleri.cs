using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace KutuphaneOdunc.E2ETests;

// #50: bonus özelliklerin (#39–#49) birlikte çalıştığını gösteren uçtan uca senaryo.
// Adımlar tek test; bir adım başarısız olursa hata mesajı hangi adım olduğunu söyler.
// Ödünç kayıtları veritabanına geçtiği için (#84) kayıt sayfasının adımları OduncKayitlariTestleri'ne taşındı;
// senaryo #87'de yeni akışa göre yeniden yazılacak.
public class BonusSenaryoTestleri : E2ETest
{
    public BonusSenaryoTestleri(AppFixture app) : base(app) { }

    private const string Kitap1Id = "B001";

    private ILocator ProfilAlani => Page.Locator(".profile-badge");
    private ILocator Rozet => Page.Locator("nav a[href='my-loans'] .loan-badge");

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

    [Fact(Skip = "Senaryo profil ve rozet için localStorage kullanıyor; #87'de yeni akışa göre yeniden yazılacak.")]
    public async Task Bonus_ozellikler_uctan_uca_birlikte_calismali()
    {
        await Adim("1. Profil oluştur → avatar ve ad menüde görünüyor", async () =>
        {
            await GitAsync("/profile");
            await Expect(ProfilAlani.Locator(".name")).ToHaveTextAsync("Profil oluştur");

            await Page.Locator("#profile-fullname").FillAsync(Ad);
            await Page.Locator("#profile-email").FillAsync(Eposta);
            await Page.Locator(".save-button").ClickAsync();

            await Expect(Page.Locator(".feedback")).ToHaveTextAsync("Profiliniz kaydedildi.");
            await Expect(ProfilAlani.Locator(".avatar")).ToHaveTextAsync("AY");
            await Expect(ProfilAlani.Locator(".name")).ToHaveTextAsync(Ad);
            // Okunan ad aria-label'dan değil linkin içeriğinden geliyor (#67); tarayıcının hesapladığı ad kontrol ediliyor.
            await Expect(ProfilAlani.Locator("a")).ToHaveAccessibleNameAsync($"Profilim: {Ad}");
        });

        await Adim("2. Kitap ödünç al → form profilden dolu, başarı bildirimi, rozet 1", async () =>
        {
            await FormuAcAsync(Kitap1Id);
            await Expect(Page.Locator(".profile-hint")).ToHaveCountAsync(0);
            await Expect(Page.Locator("#borrow-fullname")).ToHaveValueAsync(Ad);
            await Expect(Page.Locator("#borrow-email")).ToHaveValueAsync(Eposta);

            await FormuGonderAsync();

            await Expect(Page.Locator(".result .code")).ToBeVisibleAsync();
            await Expect(Page.Locator(".toast-item.success .toast-text")).ToContainTextAsync("Kitap ödünç alındı.");
            await Expect(Rozet).ToHaveTextAsync("1");
        });

        await Adim("3. Profili sil → menü 'Profil oluştur'a dönüyor, form boş geliyor", async () =>
        {
            await GitAsync("/profile");
            await Page.Locator(".delete-button").ClickAsync();
            await Page.Locator(".confirm-yes").ClickAsync();

            await Expect(Page.Locator(".feedback")).ToHaveTextAsync("Profiliniz silindi.");
            await Expect(ProfilAlani.Locator(".name")).ToHaveTextAsync("Profil oluştur");
            await Expect(ProfilAlani.Locator("a")).ToHaveAccessibleNameAsync("Profil oluştur");

            await FormuAcAsync("B004");
            await Expect(Page.Locator(".profile-hint")).ToBeVisibleAsync();
            await Expect(Page.Locator("#borrow-fullname")).ToHaveValueAsync("");
            await Expect(Page.Locator("#borrow-email")).ToHaveValueAsync("");
        });

        await Adim("4. F5 → rozet duruyor, silinen profil geri gelmiyor (K11)", async () =>
        {
            await YenileAsync();

            await Expect(Rozet).ToHaveTextAsync("1");
            await Expect(ProfilAlani.Locator(".name")).ToHaveTextAsync("Profil oluştur");
        });
    }

    [Fact]
    public async Task Kaydedilen_profil_yenilemeden_sonra_menude_durmali()
    {
        // Senaryonun son adımı silinmiş profili kontrol ediyor; kayıtlı profilin kalıcılığı burada.
        await GitAsync("/profile");
        await Page.Locator("#profile-fullname").FillAsync(Ad);
        await Page.Locator("#profile-email").FillAsync(Eposta);
        await Page.Locator(".save-button").ClickAsync();
        await Expect(Page.Locator(".feedback")).ToBeVisibleAsync();

        await YenileAsync();

        await Expect(ProfilAlani.Locator(".name")).ToHaveTextAsync(Ad);
        await Expect(Page.Locator("#profile-fullname")).ToHaveValueAsync(Ad);
    }
}
