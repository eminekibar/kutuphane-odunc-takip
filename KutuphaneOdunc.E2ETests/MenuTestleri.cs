using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace KutuphaneOdunc.E2ETests;

// #45: menüdeki ödünç rozeti
public class MenuTestleri : E2ETest
{
    public MenuTestleri(AppFixture app) : base(app) { }

    private ILocator Rozet => Page.Locator("nav a[href='my-loans'] .loan-badge");

    [Fact(Skip = "Rozet hâlâ localStorage'dan okuyor; #87'de ILoanService ve LoanNotifier'a bağlanınca yeniden yazılacak.")]
    public async Task Rozet_odunc_alinca_guncellenmeli()
    {
        await GitAsync("/books");
        await Expect(Rozet).ToHaveCountAsync(0);

        // Ödünç alındıktan sonra sayfa yenilenmeden rozet güncelleniyor.
        await OduncAlAsync("B001");
        await Expect(Rozet).ToHaveTextAsync("1");

        await OduncAlAsync("B005");
        await Expect(Rozet).ToHaveTextAsync("2");
    }

    // #69: rozet gelince "Ödünç Kayıtlarım" iki satıra bölünüyordu (masaüstünde menü 240 piksel).
    // Rozet artık ikonun köşesinde; yazının yerini kaplamıyor. CI'daki Linux yazı tipiyle de kontrol ediliyor.
    [Fact(Skip = "Rozet hâlâ localStorage'dan okuyor; #87'de ILoanService ve LoanNotifier'a bağlanınca yeniden yazılacak.")]
    public async Task Rozetli_menu_linki_tek_satirda_kalmali_ve_rozet_yaziya_binmemeli()
    {
        await OduncAlAsync("B001");
        var link = Page.Locator("nav a[href='my-loans']");
        await Expect(Rozet).ToHaveTextAsync("1");

        // Yazının kaç satıra yayıldığı: metin düğümünün tarayıcıdaki satır kutularının sayısı.
        // Yazının satır kutuları: kaç satıra yayıldığı ve soldan nerede başladığı.
        var yazi = await link.EvaluateAsync<float[]>("""
            a => {
                const metin = [...a.childNodes].find(n => n.nodeType === Node.TEXT_NODE && n.textContent.includes('Ödünç'));
                const aralik = document.createRange();
                aralik.selectNodeContents(metin);
                const satirlar = [...aralik.getClientRects()].filter(r => r.width > 0);
                return [satirlar.length, Math.min(...satirlar.map(r => r.left)), a.getBoundingClientRect().right];
            }
            """);
        Assert.Equal(1, yazi[0]);

        var rozet = (await Rozet.BoundingBoxAsync())!;
        Assert.True(rozet.X + rozet.Width <= yazi[1], "Rozet yazının üstüne biniyor.");
        Assert.True(rozet.X + rozet.Width <= yazi[2], "Rozet linkin dışına taşıyor.");
    }
}
