using static Microsoft.Playwright.Assertions;

namespace KutuphaneOdunc.E2ETests;

// Identity'nin giriş ve kayıt sayfaları sunucuda statik render ediliyor (etkileşimli değil).
// Menüdeki bileşenler bu modda tarayıcıya (localStorage) erişmeye çalışırsa sayfa 500 hatası veriyordu.
public class HesapSayfalariTestleri : E2ETest
{
    public HesapSayfalariTestleri(AppFixture app) : base(app) { }

    // Sayfalar giriş yapmamış kullanıcının göreceği haliyle deneniyor.
    protected override string? Hesap => null;

    [Theory]
    [InlineData("/Account/Login")]
    [InlineData("/Account/Register")]
    public async Task Hesap_sayfasi_hatasiz_acilmali_ve_sifre_alani_gorunmeli(string adres)
    {
        var cevap = await Page.GotoAsync(adres);

        Assert.NotNull(cevap);
        Assert.Equal(200, cevap!.Status);
        await Expect(Page.Locator(".page")).ToBeVisibleAsync();
        await Expect(Page.Locator("input[type=password]").First).ToBeVisibleAsync();
    }
}
