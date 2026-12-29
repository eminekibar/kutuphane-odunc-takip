using Bunit;
using KutuphaneOdunc.Components.Pages;
using KutuphaneOdunc.Models;
using KutuphaneOdunc.Services;
using KutuphaneOdunc.Tests.Fakes;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using static KutuphaneOdunc.Tests.Fakes.TestData;

namespace KutuphaneOdunc.Tests.Pages;

// /books/{id}: veri ICatalogService'ten, ödünç alma ILoanService'ten, kullanıcı ICurrentUser'dan (#83).
// Kuralların kendisi (son kopya, açık kayıt, rol) LoanServiceTests'te; burada sayfanın servisin sonucunu
// doğru gösterdiği deneniyor.
public class BookDetailPageTests : BunitContext
{
    private static readonly DateTime Bugun = new(2026, 11, 10);

    private readonly Dictionary<string, BookView> _kitaplar = new()
    {
        ["B001"] = KitapGorunumu("B001", "Yazılım Tasarımına Giriş", "Ayşe Yılmaz", "Bilgisayar Bilimleri", toplam: 5, mevcut: 3),
        ["B003"] = KitapGorunumu("B003", "Veri Yapıları ve Algoritmalar", "Can Öztürk", "Bilgisayar Bilimleri", toplam: 4, mevcut: 4),
        ["B002"] = KitapGorunumu("B002", "Araştırma Yöntemlerine Giriş", "Murat Demir", "Bilim", toplam: 2, mevcut: 0)
    };

    private readonly FakeLoanService _odunc = new();
    private readonly FakeCurrentUser _kullanici = new();
    private readonly LoanNotifier _haberci = new();
    private readonly ApplicationUser _uye = Uye("Deniz Yılmaz", "uye1@kutuphane.test");

    public BookDetailPageTests()
    {
        Services.AddSingleton<ICatalogService>(new DegisenKatalog(_kitaplar));
        Services.AddSingleton<ILoanService>(_odunc);
        Services.AddSingleton<ICurrentUser>(_kullanici);
        Services.AddScoped<ToastService>();
        Services.AddSingleton(_haberci);

        _kullanici.GirisYap(_uye, Roles.Member);
        _odunc.Odunc = OduncAl;
    }

    // Servisin başarılı ödünç almada yaptığının özeti: kopya bir azalır, kayıt üyenin listesine girer.
    private OperationResult OduncAl(string kitapId, BorrowFormModel form)
    {
        var kitap = _kitaplar[kitapId];
        _kitaplar[kitapId] = kitap with { AvailableCopies = kitap.AvailableCopies - 1 };

        var kayit = new Loan { Code = "LIB-2026-105", BookId = kitapId, BorrowedAt = Bugun, DueAt = Bugun.AddDays(14) };
        _odunc.Kayitlar.Add(new LoanView(kayit.Code, kitapId, kitap.Title, form.FullName, form.Email,
            kayit.BorrowedAt, kayit.DueAt, IsExtended: false, ReturnedAt: null));
        return OperationResult.Ok($"Kitap ödünç alındı. Ödünç kodunuz: {kayit.Code}", kayit);
    }

    private IRenderedComponent<BookDetail> SayfayiAc(string id)
    {
        var cut = Render<BookDetail>(p => p.Add(x => x.Id, id));
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(".loading")));
        return cut;
    }

    private static void FormuOnaylaVeGonder(IRenderedComponent<BookDetail> cut)
    {
        cut.Find("#borrow-accept").Change(true);
        cut.Find("form").Submit();
    }

    private static string MevcutKopya(IRenderedComponent<BookDetail> cut) =>
        cut.Find(".available").TextContent.Trim();

    [Fact]
    public void Kitap_bilgileri_gosterilmeli_ve_form_kapali_olmali()
    {
        var cut = SayfayiAc("B001");

        Assert.Equal("Yazılım Tasarımına Giriş", cut.Find("h1").TextContent);
        Assert.Equal("3", MevcutKopya(cut));
        Assert.Empty(cut.FindAll("form"));
    }

    // Butonun dört durumu

    [Fact]
    public void Giris_yapilmamissa_giris_linki_gorunmeli()
    {
        _kullanici.CikisYap();

        var cut = SayfayiAc("B001");

        Assert.Empty(cut.FindAll(".borrow-button"));
        Assert.Equal("Account/Login?ReturnUrl=%2Fbooks%2FB001", cut.Find(".sign-in-link").GetAttribute("href"));
    }

    [Fact]
    public void Gorevli_hesabinda_buton_pasif_olmali()
    {
        _kullanici.GirisYap(Uye("Selin Kaya", "gorevli@kutuphane.test"), Roles.Staff);

        var cut = SayfayiAc("B001");

        Assert.True(cut.Find(".borrow-button").HasAttribute("disabled"));
        Assert.Equal("Görevli hesabıyla ödünç alınamaz.", cut.Find(".borrow-reason").TextContent.Trim());
    }

    [Fact]
    public void Acik_kaydi_olan_uyede_buton_pasif_olmali_ve_kayda_link_olmali()
    {
        _odunc.Kayitlar.Add(new LoanView("LIB-2026-102", "B001", "Yazılım Tasarımına Giriş", "Deniz Yılmaz",
            "uye1@kutuphane.test", Bugun.AddDays(-5), Bugun.AddDays(9), IsExtended: false, ReturnedAt: null));

        var cut = SayfayiAc("B001");

        Assert.True(cut.Find(".borrow-button").HasAttribute("disabled"));
        Assert.StartsWith("Bu kitabı zaten ödünç aldınız.", cut.Find(".borrow-reason").TextContent.Trim());
        Assert.Equal("my-loans/LIB-2026-102", cut.Find(".borrow-reason a").GetAttribute("href"));
    }

    [Fact]
    public void Iade_edilmis_eski_kayit_butonu_pasif_yapmamali()
    {
        _odunc.Kayitlar.Add(new LoanView("LIB-2026-103", "B001", "Yazılım Tasarımına Giriş", "Deniz Yılmaz",
            "uye1@kutuphane.test", Bugun.AddDays(-30), Bugun.AddDays(-16), IsExtended: false, ReturnedAt: Bugun.AddDays(-20)));

        var cut = SayfayiAc("B001");

        Assert.False(cut.Find(".borrow-button").HasAttribute("disabled"));
    }

    [Fact]
    public void Kopyasi_kalmayan_kitapta_buton_pasif_olmali()
    {
        var cut = SayfayiAc("B002");

        Assert.True(cut.Find(".borrow-button").HasAttribute("disabled"));
        Assert.Equal("Şu anda ödünç alınabilir kopya yok.", cut.Find(".borrow-reason").TextContent.Trim());
    }

    // Form

    [Fact]
    public void Odunc_Al_a_tiklaninca_form_profil_bilgileriyle_dolu_acilmali()
    {
        var cut = SayfayiAc("B001");

        cut.Find(".borrow-button").Click();

        Assert.Equal("Deniz Yılmaz", cut.Find("#borrow-fullname").GetAttribute("value"));
        Assert.Equal("uye1@kutuphane.test", cut.Find("#borrow-email").GetAttribute("value"));
    }

    [Fact]
    public void Vazgec_formu_kapatmali()
    {
        var cut = SayfayiAc("B001");
        cut.Find(".borrow-button").Click();

        cut.Find("button.btn-outline-secondary").Click();

        Assert.Empty(cut.FindAll("form"));
    }

    [Fact]
    public void Onay_kutusu_isaretlenmeden_servis_cagrilmamali()
    {
        var cut = SayfayiAc("B001");
        cut.Find(".borrow-button").Click();

        cut.Find("form").Submit();

        Assert.Empty(_odunc.Kayitlar);
        Assert.Equal("Devam etmek için onay kutusunu işaretleyin.", cut.Find(".validation-message").TextContent);
    }

    // Sonuç

    [Fact]
    public void Basarili_odunc_sonrasi_kod_teslim_tarihi_ve_link_gorunmeli()
    {
        var cut = SayfayiAc("B001");

        cut.Find(".borrow-button").Click();
        FormuOnaylaVeGonder(cut);

        cut.WaitForAssertion(() => Assert.NotNull(cut.Find(".alert-success")));
        var bilgiler = cut.FindAll(".result-facts dd").Select(d => d.TextContent).ToList();
        Assert.Equal(new[] { "LIB-2026-105", "24.11.2026" }, bilgiler);
        Assert.Equal("my-loans", cut.Find(".alert-success a").GetAttribute("href"));
        Assert.Empty(cut.FindAll("form"));
    }

    [Fact]
    public void Basarili_odunc_sonrasi_kopya_veritabanindan_yeniden_okunmali_ve_buton_pasif_olmali()
    {
        var cut = SayfayiAc("B001");

        cut.Find(".borrow-button").Click();
        FormuOnaylaVeGonder(cut);

        cut.WaitForAssertion(() => Assert.Equal("2", MevcutKopya(cut)));
        Assert.True(cut.Find(".borrow-button").HasAttribute("disabled"));
        Assert.Equal("my-loans/LIB-2026-105", cut.Find(".borrow-reason a").GetAttribute("href"));
    }

    [Fact]
    public void Odunc_alininca_basari_bildirimi_gosterilmeli()
    {
        var cut = SayfayiAc("B001");

        cut.Find(".borrow-button").Click();
        FormuOnaylaVeGonder(cut);

        var toasts = Services.GetRequiredService<ToastService>();
        cut.WaitForAssertion(() => Assert.Single(toasts.Messages));
        Assert.Equal(ToastKind.Success, toasts.Messages[0].Kind);
        Assert.Equal("Kitap ödünç alındı. Ödünç kodunuz: LIB-2026-105", toasts.Messages[0].Text);
    }

    [Fact]
    public void Odunc_alininca_menuye_haber_verilmeli()
    {
        var haber = 0;
        _haberci.Changed += () => haber++;
        var cut = SayfayiAc("B001");

        cut.Find(".borrow-button").Click();
        FormuOnaylaVeGonder(cut);

        cut.WaitForAssertion(() => Assert.Equal(1, haber));
    }

    // Form açıkken son kopya başka bir üye tarafından alındı: servis reddeder, sayfa güncel sayıyı gösterir.
    [Fact]
    public void Odunc_reddedilirse_servis_mesaji_gorunmeli_ve_kopya_yeniden_okunmali()
    {
        const string Mesaj = "Bu kitabın son kopyası az önce başka bir üye tarafından ödünç alındı.";
        _odunc.Odunc = (kitapId, _) =>
        {
            _kitaplar[kitapId] = _kitaplar[kitapId] with { AvailableCopies = 0 };
            return OperationResult.Fail(Mesaj);
        };
        var cut = SayfayiAc("B001");

        cut.Find(".borrow-button").Click();
        FormuOnaylaVeGonder(cut);

        cut.WaitForAssertion(() => Assert.Equal(Mesaj, cut.Find(".result[role=alert]").TextContent.Trim()));
        Assert.Empty(cut.FindAll(".alert-success"));
        Assert.Equal("0", MevcutKopya(cut));
        Assert.Equal("Şu anda ödünç alınabilir kopya yok.", cut.Find(".borrow-reason").TextContent.Trim());
        Assert.Equal(ToastKind.Error, Services.GetRequiredService<ToastService>().Messages.Single().Kind);
    }

    [Fact]
    public void Odunc_sonrasi_odak_sonuc_kutusuna_tasinmali()
    {
        var cut = SayfayiAc("B001");

        cut.Find(".borrow-button").Click();
        FormuOnaylaVeGonder(cut);

        // FocusAsync'in hangi elemana çağrıldığı, elemanın bUnit'in verdiği referans kimliğiyle karşılaştırılıyor.
        cut.WaitForAssertion(() =>
        {
            var focus = JSInterop.VerifyFocusAsyncInvoke();
            var reference = (ElementReference)focus.Arguments[0]!;
            Assert.Equal(reference.Id, cut.Find(".result").GetAttribute("blazor:elementreference"));
        });
        Assert.Equal("-1", cut.Find(".result").GetAttribute("tabindex"));
    }

    // Adres ve hata durumları

    [Fact]
    public void Gecersiz_id_de_Kitap_bulunamadi_ve_liste_linki_gorunmeli()
    {
        var cut = SayfayiAc("B999");

        Assert.Equal("Kitap bulunamadı", cut.Find("h1").TextContent);
        Assert.Equal("books", cut.Find(".not-found a").GetAttribute("href"));
        Assert.Empty(cut.FindAll(".book-details"));
    }

    [Fact]
    public void Id_buyuk_kucuk_harf_farkiyla_da_bulunmali()
    {
        var cut = SayfayiAc("b001");

        Assert.Equal("Yazılım Tasarımına Giriş", cut.Find("h1").TextContent);
    }

    [Fact]
    public void Kitap_okunamazsa_hata_mesaji_gorunmeli()
    {
        Services.AddSingleton<ICatalogService>(new HataVerenKatalog());

        var cut = SayfayiAc("B001");

        Assert.Contains("Kitap bilgileri yüklenemedi", cut.Find(".alert-danger").TextContent);
        Assert.Empty(cut.FindAll(".book-details"));
    }

    // #48: benzer kitaplar

    [Fact]
    public void Benzer_kitaplar_bolumunde_ayni_kategoriden_kitap_gorunmeli()
    {
        var cut = SayfayiAc("B001");

        var basliklar = cut.FindAll(".similar-books .book-card .title").Select(t => t.TextContent).ToList();
        Assert.Equal(new[] { "Veri Yapıları ve Algoritmalar" }, basliklar);
    }

    [Fact]
    public void Benzer_kitaba_tiklaninca_adres_ve_gosterilen_kitap_degismeli()
    {
        JSInterop.SetupVoid("scrollTo", _ => true).SetVoidResult();
        var navigation = Services.GetRequiredService<NavigationManager>();
        var cut = SayfayiAc("B001");

        cut.Find(".similar-books .book-card").Click();

        Assert.EndsWith("/books/B003", navigation.Uri);

        // Gerçek uygulamada Router bu adres için aynı sayfa bileşenine yeni Id'yi veriyor; testte bunu biz yapıyoruz.
        cut.Render(p => p.Add(x => x.Id, "B003"));

        cut.WaitForAssertion(() => Assert.Equal("Veri Yapıları ve Algoritmalar", cut.Find("h1").TextContent));
        Assert.Equal("4", MevcutKopya(cut));
        Assert.Equal(new[] { "Yazılım Tasarımına Giriş" },
            cut.FindAll(".similar-books .book-card .title").Select(t => t.TextContent));
    }

    [Fact]
    public void Baska_kitaba_gecince_acik_form_ve_sonuc_sifirlanmali()
    {
        JSInterop.SetupVoid("scrollTo", _ => true).SetVoidResult();
        var cut = SayfayiAc("B001");
        cut.Find(".borrow-button").Click();
        Assert.NotEmpty(cut.FindAll("form"));

        cut.Render(p => p.Add(x => x.Id, "B003"));

        cut.WaitForAssertion(() => Assert.Equal("Veri Yapıları ve Algoritmalar", cut.Find("h1").TextContent));
        Assert.Empty(cut.FindAll("form"));
        Assert.Empty(cut.FindAll(".result"));
    }

    [Fact]
    public void Baska_kitaba_gecince_sayfa_en_uste_kaymali_ve_odak_basliga_gitmeli()
    {
        JSInterop.SetupVoid("scrollTo", _ => true).SetVoidResult();
        var cut = SayfayiAc("B001");

        cut.Render(p => p.Add(x => x.Id, "B003"));

        cut.WaitForAssertion(() =>
        {
            var kaydirma = JSInterop.VerifyInvoke("scrollTo");
            Assert.Equal(new object?[] { 0, 0 }, kaydirma.Arguments);
            // Başlık BookDetails'in içinde; bUnit alt bileşendeki elemanın kimliğini HTML'e yazmadığı için
            // odak çağrısının yapıldığı ve başlığın odaklanabilir olduğu kontrol ediliyor (tarayıcıda da denendi).
            JSInterop.VerifyFocusAsyncInvoke();
        });
        Assert.Equal("-1", cut.Find("h1").GetAttribute("tabindex"));
        Assert.Equal("Veri Yapıları ve Algoritmalar", cut.Find("h1").TextContent);
    }

    [Fact]
    public void Ilk_acilista_sayfa_kaydirilmamali()
    {
        // scrollTo ayarlanmadı: bUnit'in katı modunda çağrılsaydı test hata verirdi.
        var cut = SayfayiAc("B001");

        Assert.Empty(JSInterop.Invocations["scrollTo"]);
        Assert.Equal("Yazılım Tasarımına Giriş", cut.Find("h1").TextContent);
    }

    // Kopya sayısı testte değişebilsin diye kitapları sözlükten okuyan katalog.
    private sealed class DegisenKatalog(Dictionary<string, BookView> kitaplar) : ICatalogService
    {
        public Task<IReadOnlyList<BookView>> GetBooksAsync() =>
            Task.FromResult<IReadOnlyList<BookView>>(kitaplar.Values.OrderBy(b => b.Title).ToList());

        public Task<BookView?> GetBookAsync(string id) => Task.FromResult(kitaplar.GetValueOrDefault(id));

        public Task<IReadOnlyList<Category>> GetCategoriesAsync() => Task.FromResult<IReadOnlyList<Category>>(
            kitaplar.Values.Select(b => Kategori(b.CategoryName)).Distinct().ToList());
    }

    private sealed class HataVerenKatalog : ICatalogService
    {
        private static Task<T> Hata<T>() => Task.FromException<T>(new InvalidOperationException("Veritabanına ulaşılamadı."));

        public Task<IReadOnlyList<BookView>> GetBooksAsync() => Hata<IReadOnlyList<BookView>>();
        public Task<BookView?> GetBookAsync(string id) => Hata<BookView?>();
        public Task<IReadOnlyList<Category>> GetCategoriesAsync() => Hata<IReadOnlyList<Category>>();
    }
}
