using KutuphaneOdunc.Models;
using KutuphaneOdunc.Services;
using KutuphaneOdunc.Tests.Fakes;
using Microsoft.EntityFrameworkCore;

namespace KutuphaneOdunc.Tests.Services;

public class CatalogAdminServiceTests : IAsyncLifetime
{
    private static readonly FixedTimeProvider Saat = new(new DateTime(2026, 12, 25));

    private readonly FakeCurrentUser _user = new();
    private TestDb _db = null!;
    private CatalogAdminService _service = null!;
    private CatalogService _catalog = null!;

    public async Task InitializeAsync()
    {
        _db = await TestDb.OlusturAsync(Saat);
        _service = new CatalogAdminService(_db.Factory, _user);
        _catalog = new CatalogService(_db.Factory);
        _user.GirisYap(_db.Gorevli, Roles.Staff);
    }

    public async Task DisposeAsync() => await _db.DisposeAsync();

    private async Task<BookView> KitapAsync(string id) => (await _catalog.GetBookAsync(id))!;

    // Kitabın şu anki bilgileriyle dolu form; test sadece ilgilendiği alanı değiştirir.
    private static BookEditModel Form(BookView book, int? toplam = null) => new()
    {
        Title = book.Title,
        Author = book.Author,
        CategoryId = book.CategoryId,
        Publisher = book.Publisher,
        PublicationYear = book.PublicationYear,
        CoverUrl = book.CoverUrl,
        TotalCopies = toplam ?? book.TotalCopies
    };

    private static void Reddedildi(string mesaj, OperationResult sonuc)
    {
        Assert.False(sonuc.Success);
        Assert.Equal(mesaj, sonuc.Message);
    }

    [Fact]
    public async Task Toplam_kopya_acik_kayit_sayisinin_altina_dusurulememeli()
    {
        // B003: 4 kopya, 1 açık kayıt (101).
        var once = await KitapAsync("B003");

        Reddedildi(
            "Toplam kopya, iade edilmemiş ödünç sayısının (1) altına düşürülemez.",
            await _service.UpdateBookAsync("B003", Form(once, toplam: 0)));
        Assert.Equal(once, await KitapAsync("B003"));

        Assert.True((await _service.UpdateBookAsync("B003", Form(once, toplam: 1))).Success);
        var sonra = await KitapAsync("B003");
        Assert.Equal(1, sonra.TotalCopies);
        Assert.Equal(0, sonra.AvailableCopies);
    }

    [Fact]
    public async Task Toplam_kopya_artinca_kullanilabilir_de_ayni_kadar_artmali()
    {
        var once = await KitapAsync("B003");

        await _service.UpdateBookAsync("B003", Form(once, toplam: once.TotalCopies + 3));

        Assert.Equal(once.AvailableCopies + 3, (await KitapAsync("B003")).AvailableCopies);
    }

    [Fact]
    public async Task Kitap_bilgileri_guncellenmeli()
    {
        var once = await KitapAsync("B001");
        var form = Form(once);
        form.Title = "  Yeni Ad  ";
        form.CategoryId = (await KitapAsync("B014")).CategoryId;
        form.PublicationYear = 2001;
        form.CoverUrl = " ";

        Assert.True((await _service.UpdateBookAsync("B001", form)).Success);

        var sonra = await KitapAsync("B001");
        Assert.Equal("Yeni Ad", sonra.Title);
        Assert.Equal("Tarih", sonra.CategoryName);
        Assert.Equal(2001, sonra.PublicationYear);
        Assert.Null(sonra.CoverUrl);
        Assert.Equal(once.AvailableCopies, sonra.AvailableCopies);
    }

    [Fact]
    public async Task Yeni_kitap_siradaki_kimlikle_eklenmeli()
    {
        var form = Form(await KitapAsync("B001"), toplam: 2);
        form.Title = "Yepyeni Kitap";

        Assert.True((await _service.CreateBookAsync(form)).Success);

        var kitap = Assert.Single(await _catalog.GetBooksAsync(), b => b.Id == "B019");
        Assert.Equal("Yepyeni Kitap", kitap.Title);
        Assert.Equal(2, kitap.TotalCopies);
        Assert.Equal(2, kitap.AvailableCopies);
    }

    [Fact]
    public async Task Uye_ve_giris_yapmamis_kullanici_katalogu_degistirememeli()
    {
        const string mesaj = "Bu işlem için görevli yetkisi gerekir.";
        var once = await KitapAsync("B001");

        _user.GirisYap(_db.Uye1, Roles.Member);
        Reddedildi(mesaj, await _service.UpdateBookAsync("B001", Form(once, toplam: 50)));
        Reddedildi(mesaj, await _service.CreateBookAsync(Form(once)));

        _user.CikisYap();
        Reddedildi(mesaj, await _service.UpdateBookAsync("B001", Form(once, toplam: 50)));

        Assert.Equal(once, await KitapAsync("B001"));
        Assert.Equal(18, (await _catalog.GetBooksAsync()).Count);
    }

    [Fact]
    public async Task Gecersiz_form_olmayan_kitap_ve_olmayan_kategori_reddedilmeli()
    {
        var once = await KitapAsync("B001");
        var bosBaslik = Form(once);
        bosBaslik.Title = "";
        var yanlisKategori = Form(once);
        yanlisKategori.CategoryId = 999;

        Reddedildi("Form bilgileri geçersiz.", await _service.UpdateBookAsync("B001", bosBaslik));
        Reddedildi("Form bilgileri geçersiz.", await _service.CreateBookAsync(bosBaslik));
        Reddedildi("Kategori bulunamadı.", await _service.UpdateBookAsync("B001", yanlisKategori));
        Reddedildi("Kategori bulunamadı.", await _service.CreateBookAsync(yanlisKategori));
        Reddedildi("Kitap bulunamadı.", await _service.UpdateBookAsync("B999", Form(once)));

        Assert.Equal(once, await KitapAsync("B001"));
    }

    // Görevli toplamı 0'a indirirken bir üye aynı anda son kopyayı isterse sadece biri olabilmeli.
    [Fact]
    public async Task Kopya_azaltma_ve_odunc_alma_ayni_anda_gelirse_kural_bozulmamali()
    {
        await using var db = await TestDb.DosyadaOlusturAsync(Saat);
        var gorevli = new FakeCurrentUser();
        gorevli.GirisYap(db.Gorevli, Roles.Staff);
        var uye = new FakeCurrentUser();
        uye.GirisYap(db.Uye1, Roles.Member);

        var katalog = new CatalogAdminService(db.Factory, gorevli);
        var odunc = new LoanService(db.Factory, uye, Saat);
        var kitap = (await new CatalogService(db.Factory).GetBookAsync("B005"))!;

        var azaltma = Task.Run(() => katalog.UpdateBookAsync("B005", Form(kitap, toplam: 0)));
        var alma = Task.Run(() => odunc.BorrowAsync("B005", new BorrowFormModel { FullName = "Deniz Yılmaz", Email = "uye1@kutuphane.test", AcceptTerms = true }));
        await Task.WhenAll(azaltma, alma);

        Assert.True((await azaltma).Success ^ (await alma).Success);
        await using var context = await db.Factory.CreateDbContextAsync();
        var sonra = await context.Books.Include(b => b.Loans).SingleAsync(b => b.Id == "B005");
        Assert.Equal(sonra.TotalCopies - sonra.Loans.Count(l => l.ReturnedAt is null), sonra.AvailableCopies);
    }
}
