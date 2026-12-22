using KutuphaneOdunc.Data;
using KutuphaneOdunc.Models;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace KutuphaneOdunc.Tests.Data;

// Veritabanı kısıtlarını gerçek SQLite üzerinde dener. Veritabanı bellekte duruyor ve uygulamanın
// kendi migration'ı ile oluşturuluyor; yani test edilen şema, uygulamanın kullandığı şemanın aynısı.
public class ModelTests : IAsyncLifetime
{
    // Bellekteki SQLite veritabanı bağlantı kapanınca siliniyor; test boyunca açık tutuluyor.
    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private DbContextOptions<ApplicationDbContext> _options = null!;

    private static readonly DateTime Today = new(2026, 12, 22);

    public async Task InitializeAsync()
    {
        await _connection.OpenAsync();
        _options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(_connection).Options;

        await using var db = NewContext();
        await db.Database.MigrateAsync();

        var roman = new Category { Name = "Roman" };
        db.Categories.Add(roman);
        db.Books.Add(new Book { Id = "B001", Title = "Kitap 1", Author = "Yazar", Category = roman, TotalCopies = 2, AvailableCopies = 2 });
        db.Books.Add(new Book { Id = "B002", Title = "Kitap 2", Author = "Yazar", Category = roman, TotalCopies = 1, AvailableCopies = 1 });
        db.Users.Add(new ApplicationUser { Id = "uye1", UserName = "uye1@kutuphane.test", FullName = "Ayşe Yılmaz" });
        db.Users.Add(new ApplicationUser { Id = "uye2", UserName = "uye2@kutuphane.test", FullName = "Ali Kaya" });
        await db.SaveChangesAsync();
    }

    public async Task DisposeAsync() => await _connection.DisposeAsync();

    private ApplicationDbContext NewContext() => new(_options);

    private static Loan Kayit(string kod, string kitapId = "B001", string uyeId = "uye1", DateTime? iade = null) => new()
    {
        Code = kod,
        BookId = kitapId,
        MemberId = uyeId,
        BorrowedAt = Today,
        DueAt = Today.AddDays(14),
        ReturnedAt = iade
    };

    private async Task KaydetAsync(params Loan[] kayitlar)
    {
        await using var db = NewContext();
        db.Loans.AddRange(kayitlar);
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task Ayni_kodla_ikinci_kayit_eklenememeli()
    {
        await KaydetAsync(Kayit("LIB-2026-101"));

        await Assert.ThrowsAsync<DbUpdateException>(() => KaydetAsync(Kayit("LIB-2026-101", kitapId: "B002")));
    }

    [Fact]
    public async Task Ayni_uye_ayni_kitap_icin_iki_acik_kayit_tutamamali()
    {
        await KaydetAsync(Kayit("LIB-2026-101"));

        await Assert.ThrowsAsync<DbUpdateException>(() => KaydetAsync(Kayit("LIB-2026-102")));
    }

    [Fact]
    public async Task Iade_edilmis_kayittan_sonra_ayni_kitap_tekrar_odunc_alinabilmeli()
    {
        await KaydetAsync(Kayit("LIB-2026-101", iade: Today.AddDays(3)));

        await KaydetAsync(Kayit("LIB-2026-102"));

        await using var db = NewContext();
        Assert.Equal(2, await db.Loans.CountAsync(l => l.BookId == "B001" && l.MemberId == "uye1"));
    }

    [Fact]
    public async Task Farkli_uyeler_ayni_kitabi_ayni_anda_odunc_alabilmeli()
    {
        await KaydetAsync(Kayit("LIB-2026-101", uyeId: "uye1"), Kayit("LIB-2026-102", uyeId: "uye2"));

        await using var db = NewContext();
        Assert.Equal(2, await db.Loans.CountAsync(l => l.BookId == "B001" && l.ReturnedAt == null));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(3)]
    public async Task Kullanilabilir_kopya_0_ile_toplam_arasinda_olmali(int kopya)
    {
        await using var db = NewContext();
        var kitap = await db.Books.SingleAsync(b => b.Id == "B001");
        kitap.AvailableCopies = kopya;

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Toplam_kopya_negatif_olamamali()
    {
        await using var db = NewContext();
        db.Books.Add(new Book { Id = "B099", Title = "Kitap", Author = "Yazar", CategoryId = 1, TotalCopies = -1, AvailableCopies = 0 });

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Ayni_adla_ikinci_kategori_eklenememeli()
    {
        await using var db = NewContext();
        db.Categories.Add(new Category { Name = "Roman" });

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Teslim_tarihi_odunc_tarihinden_once_olamamali()
    {
        var kayit = Kayit("LIB-2026-101");
        kayit.DueAt = Today.AddDays(-1);

        await Assert.ThrowsAsync<DbUpdateException>(() => KaydetAsync(kayit));
    }

    [Fact]
    public async Task Kaydi_olan_kitap_silinememeli()
    {
        await KaydetAsync(Kayit("LIB-2026-101", iade: Today));

        await using var db = NewContext();
        db.Books.Remove(await db.Books.SingleAsync(b => b.Id == "B001"));

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Kitabi_olan_kategori_silinememeli()
    {
        await using var db = NewContext();
        db.Categories.Remove(await db.Categories.SingleAsync(c => c.Name == "Roman"));

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Kayit_olmayan_uyeye_baglanamamali()
    {
        await Assert.ThrowsAsync<DbUpdateException>(() => KaydetAsync(Kayit("LIB-2026-101", uyeId: "olmayan")));
    }

    [Fact]
    public async Task Uyenin_kayitlari_ve_iadeyi_onaylayan_gorevli_okunabilmeli()
    {
        await using (var db = NewContext())
        {
            db.Users.Add(new ApplicationUser { Id = "gorevli", UserName = "gorevli@kutuphane.test", FullName = "Zeynep Demir" });
            await db.SaveChangesAsync();
        }

        var iade = Kayit("LIB-2026-101", iade: Today.AddDays(2));
        iade.ReturnedByStaffId = "gorevli";
        await KaydetAsync(iade, Kayit("LIB-2026-102", kitapId: "B002"), Kayit("LIB-2026-103", uyeId: "uye2"));

        await using var okuma = NewContext();
        var uye = await okuma.Users
            .Include(u => u.Loans).ThenInclude(l => l.ReturnedByStaff)
            .SingleAsync(u => u.Id == "uye1");

        Assert.Equal(["LIB-2026-101", "LIB-2026-102"], uye.Loans.Select(l => l.Code).Order());
        Assert.Equal("Zeynep Demir", uye.Loans.Single(l => l.Code == "LIB-2026-101").ReturnedByStaff?.FullName);
        Assert.Null(uye.Loans.Single(l => l.Code == "LIB-2026-102").ReturnedByStaff);
    }

    [Fact]
    public void Dates_kaydin_tarih_alanlarini_vermeli()
    {
        var kayit = Kayit("LIB-2026-101", iade: Today.AddDays(5));
        kayit.IsExtended = true;

        Assert.Equal(new LoanDates(Today, Today.AddDays(14), true, Today.AddDays(5)), kayit.Dates);
    }
}
