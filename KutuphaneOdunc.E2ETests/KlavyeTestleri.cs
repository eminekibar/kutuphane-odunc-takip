using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace KutuphaneOdunc.E2ETests;

// #50: bonus özelliklerin akışları sadece klavyeyle (Tab / Shift+Tab / Enter / Boşluk).
// Fare kullanılmıyor; tıklama yerine odak Tab ile elemana getirilip tuşa basılıyor.
public class KlavyeTestleri : E2ETest
{
    public KlavyeTestleri(AppFixture app) : base(app) { }

    private IKeyboard Klavye => Page.Keyboard;

    // Odak hedefe gelene kadar Tab'a basar. Hedefe ulaşılamazsa elemana klavyeyle gidilemiyor demektir.
    private async Task TabIleGitAsync(ILocator hedef, int enFazla = 60)
    {
        for (var i = 0; i < enFazla; i++)
        {
            if (await hedef.EvaluateAsync<bool>("e => e === document.activeElement"))
                return;
            await Klavye.PressAsync("Tab");
        }
        Assert.Fail($"{hedef} elemanına {enFazla} Tab basışında ulaşılamadı.");
    }

    private Task ProfilHazirlaAsync() => DepolamayiDegistirAsync(
        "localStorage.setItem('kutuphane.profile', JSON.stringify({ FullName: 'Ayşe Yılmaz', Email: 'ayse@ornek.com' }));");

    [Fact]
    public async Task Profil_klavyeyle_olusturulmali()
    {
        await GitAsync("/profile");

        await TabIleGitAsync(Page.Locator("#profile-fullname"));
        await Klavye.TypeAsync(Ad);
        await Klavye.PressAsync("Tab");
        await Expect(Page.Locator("#profile-email")).ToBeFocusedAsync();
        await Klavye.TypeAsync(Eposta);
        await Klavye.PressAsync("Enter");

        // Kaydedince odak mesaja taşınıyor (#39).
        await Expect(Page.Locator(".feedback")).ToBeFocusedAsync();
        await Expect(Page.Locator(".feedback")).ToHaveTextAsync("Profiliniz kaydedildi.");
        await Expect(Page.Locator(".profile-badge .name")).ToHaveTextAsync(Ad);
    }

    [Fact]
    public async Task Profil_silme_sorusu_klavyeyle_iptal_edilip_onaylanmali()
    {
        await GitAsync("/books");
        await ProfilHazirlaAsync();
        await GitAsync("/profile");

        // Sil → odak soruya taşınıyor (#39).
        await TabIleGitAsync(Page.Locator(".delete-button"));
        await Klavye.PressAsync("Enter");
        await Expect(Page.Locator(".confirm")).ToBeFocusedAsync();

        // Vazgeç (Boşluk ile) → soru kapanıyor, odak "Profili sil"e dönüyor.
        await TabIleGitAsync(Page.Locator(".confirm-no"));
        await Klavye.PressAsync("Space");
        await Expect(Page.Locator(".confirm")).ToHaveCountAsync(0);
        await Expect(Page.Locator(".delete-button")).ToBeFocusedAsync();

        // Tekrar sil → Tab ile Evet → Enter.
        await Klavye.PressAsync("Enter");
        await Expect(Page.Locator(".confirm")).ToBeFocusedAsync();
        await Klavye.PressAsync("Tab");
        await Expect(Page.Locator(".confirm-yes")).ToBeFocusedAsync();
        await Klavye.PressAsync("Enter");

        await Expect(Page.Locator(".feedback")).ToBeFocusedAsync();
        await Expect(Page.Locator(".feedback")).ToHaveTextAsync("Profiliniz silindi.");
        await Expect(Page.Locator(".profile-badge .name")).ToHaveTextAsync("Profil oluştur");
    }

    [Fact]
    public async Task Kitap_klavyeyle_profilden_dolu_formla_odunc_alinmali()
    {
        await GitAsync("/books");

        await TabIleGitAsync(KitapKarti("Yazılım Tasarımına Giriş"));
        await Klavye.PressAsync("Enter");
        await Expect(Page).ToHaveURLAsync(new System.Text.RegularExpressions.Regex("/books/B001$"));

        await TabIleGitAsync(Page.Locator(".borrow-button"));
        await Klavye.PressAsync("Enter");

        // Form oturumdaki üyenin bilgileriyle dolu geliyor (#83); onay kutusu Boşluk ile işaretleniyor.
        await TabIleGitAsync(Page.Locator("#borrow-accept"));
        await Expect(Page.Locator("#borrow-fullname")).ToHaveValueAsync("Deniz Yılmaz");
        await Klavye.PressAsync("Space");
        await Expect(Page.Locator("#borrow-accept")).ToBeCheckedAsync();
        await Klavye.PressAsync("Tab");
        await Expect(Page.Locator("main form button[type=submit]")).ToBeFocusedAsync();
        await Klavye.PressAsync("Enter");

        // Gönderince odak sonuca, bir Tab sonra "Ödünç kayıtlarıma git" linkine (#17).
        await Expect(Page.Locator(".result")).ToBeFocusedAsync();
        await Klavye.PressAsync("Tab");
        await Expect(Page.Locator(".result a[href='my-loans']")).ToBeFocusedAsync();
        await Klavye.PressAsync("Enter");
        await Expect(Page).ToHaveURLAsync(new System.Text.RegularExpressions.Regex("/my-loans$"));
    }

    [Fact]
    public async Task Teslimi_yaklasan_kayit_klavyeyle_uzatilmali()
    {
        await GirisYapAsync(Page, Uye2Eposta);
        await GitAsync("/my-loans");
        var kart = KayitKarti("Düşünmenin Kısa Tarihi");
        await Expect(kart.Locator(".badge-due-soon")).ToHaveTextAsync("Teslimi yaklaşıyor");
        await Expect(kart.Locator(".remaining")).ToHaveTextAsync("2 gün kaldı");

        await TabIleGitAsync(kart.Locator(".extend-button"));
        await Klavye.PressAsync("Enter");

        await Expect(Page.Locator(".feedback")).ToBeFocusedAsync();
        await Expect(kart.Locator(".badge-extended")).ToBeVisibleAsync();
        await Expect(kart.Locator(".badge-due-soon")).ToHaveCountAsync(0);
        await Expect(kart.Locator(".remaining")).ToHaveTextAsync("9 gün");
    }

    [Fact]
    public async Task Siralama_ve_stok_filtresi_klavyeyle_degistirilmeli()
    {
        // Örnek veride kopyası bitmiş kitap yok; tek kopyalı B005 önce yeni bir üyeye ödünç veriliyor.
        await YeniUyeOlAsync();
        await OduncAlAsync("B005");
        await GitAsync("/books");
        var ilkKart = Page.Locator(".book-card .title").First;
        var oncekiIlk = await ilkKart.TextContentAsync();

        // Açılır liste kapalıyken ok tuşu bir sonraki seçeneği seçiyor.
        await TabIleGitAsync(Page.Locator("#book-sort"));
        await Klavye.PressAsync("ArrowDown");
        await Expect(Page.Locator("#book-sort")).Not.ToHaveValueAsync(await Page.Locator("#book-sort option").First.GetAttributeAsync("value") ?? "");
        await Expect(ilkKart).Not.ToHaveTextAsync(oncekiIlk!);

        // Onay kutusu Boşluk ile işaretleniyor; stokta olmayan kitaplar gizleniyor.
        await Expect(Page.Locator(".out-of-stock")).Not.ToHaveCountAsync(0);
        await TabIleGitAsync(Page.Locator("#book-available-only"));
        await Klavye.PressAsync("Space");
        await Expect(Page.Locator("#book-available-only")).ToBeCheckedAsync();
        await Expect(Page.Locator(".out-of-stock")).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task Benzer_kitaba_klavyeyle_gecince_odak_yeni_basliga_gitmeli()
    {
        await GitAsync("/books/B001");

        var benzer = Page.Locator(".similar-books .book-card").First;
        var baslik = (await benzer.Locator(".title").TextContentAsync())!;
        await TabIleGitAsync(benzer);
        await Klavye.PressAsync("Enter");

        // Sayfa değişmeden kitap değişiyor; odak yeni kitabın başlığına taşınıyor (#48).
        await Expect(Page).Not.ToHaveURLAsync(new System.Text.RegularExpressions.Regex("/books/B001$"));
        await Expect(Page.Locator("h1")).ToHaveTextAsync(baslik);
        await Expect(Page.Locator("h1")).ToBeFocusedAsync();
        // Başlıktan sonraki ilk durak kitabın işlem alanı: aktif buton ya da (uye1 bu kitabı zaten aldıysa) kayıt linki.
        await Klavye.PressAsync("Tab");
        await Expect(Page.Locator(".book-details .actions :focus")).ToHaveCountAsync(1);
    }

    [Fact]
    public async Task Takvime_ekle_klavyeyle_dosya_indirmeli()
    {
        await GitAsync("/my-loans");

        await TabIleGitAsync(KayitKarti("Rüzgârın Getirdiği Mektuplar").Locator(".calendar-button"));
        var indirme = await Page.RunAndWaitForDownloadAsync(() => Klavye.PressAsync("Enter"));

        Assert.EndsWith(".ics", indirme.SuggestedFilename);
    }
}
