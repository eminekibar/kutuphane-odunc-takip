using KutuphaneOdunc.Data;
using KutuphaneOdunc.Models;
using KutuphaneOdunc.Tests.Fakes;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace KutuphaneOdunc.Tests.Data;

// Örnek veriyi bellekteki SQLite veritabanına, gerçek UserManager ve RoleManager ile yükler.
public class SeedDataTests : IAsyncLifetime
{
    private static readonly DateTime Today = new(2026, 12, 25);

    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private ServiceProvider _services = null!;

    public async Task InitializeAsync()
    {
        await _connection.OpenAsync();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<TimeProvider>(new FixedTimeProvider(Today.AddHours(15)));
        services.AddDbContext<ApplicationDbContext>(options => options.UseSqlite(_connection));
        services.AddIdentityCore<ApplicationUser>()
            .AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<ApplicationDbContext>();
        _services = services.BuildServiceProvider();

        await using var scope = _services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.MigrateAsync();
        await SeedData.InitializeAsync(scope.ServiceProvider);
    }

    public async Task DisposeAsync()
    {
        await _services.DisposeAsync();
        await _connection.DisposeAsync();
    }

    // Her çağrı yeni bir scope açar; veriler bellekteki nesnelerden değil veritabanından okunur.
    private async Task<T> OkuAsync<T>(Func<ApplicationDbContext, Task<T>> sorgu)
    {
        await using var scope = _services.CreateAsyncScope();
        return await sorgu(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
    }

    private Task<Loan> KayitAsync(int sira) =>
        OkuAsync(db => db.Loans.Include(l => l.Member).SingleAsync(l => l.Code == $"LIB-2026-{sira}"));

    private Task<int[]> SayilarAsync() => OkuAsync(async db => new[]
    {
        await db.Books.CountAsync(), await db.Categories.CountAsync(), await db.Users.CountAsync(),
        await db.Roles.CountAsync(), await db.UserRoles.CountAsync(), await db.Loans.CountAsync()
    });

    [Fact]
    public async Task Kitaplar_kategoriler_hesaplar_ve_kayitlar_eklenmeli()
    {
        // kitap, kategori, kullanıcı, rol, kullanıcı-rol, ödünç kaydı
        Assert.Equal(new[] { 18, 5, 3, 2, 3, 4 }, await SayilarAsync());
    }

    [Theory]
    [InlineData(SeedData.Member1Email, "Deniz Yılmaz", Roles.Member)]
    [InlineData(SeedData.Member2Email, "Can Aydın", Roles.Member)]
    [InlineData(SeedData.StaffEmail, "Selin Kaya", Roles.Staff)]
    public async Task Hesaplarin_adi_rolu_ve_sifresi_dogru_olmali(string eposta, string adSoyad, string rol)
    {
        await using var scope = _services.CreateAsyncScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        var user = await userManager.FindByEmailAsync(eposta);

        Assert.NotNull(user);
        Assert.Equal(adSoyad, user.FullName);
        Assert.True(user.EmailConfirmed);
        Assert.Equal(rol, Assert.Single(await userManager.GetRolesAsync(user)));
        Assert.True(await userManager.CheckPasswordAsync(user, SeedData.DemoPassword));
    }

    [Fact]
    public async Task Kullanilabilir_kopya_toplamdan_acik_kayitlar_dusulerek_hesaplanmali()
    {
        var books = await OkuAsync(db => db.Books.Include(b => b.Loans).ToListAsync());

        Assert.All(books, b => Assert.Equal(b.TotalCopies - b.Loans.Count(l => l.ReturnedAt is null), b.AvailableCopies));
        Assert.Equal(3, books.Single(b => b.Id == "B003").AvailableCopies);
    }

    [Theory]
    [InlineData("B005")]
    [InlineData("B012")]
    public async Task Son_kopya_denemesi_icin_tek_kopyali_kitap_bosta_olmali(string id)
    {
        var book = await OkuAsync(db => db.Books.Include(b => b.Loans).SingleAsync(b => b.Id == id));

        Assert.Equal(1, book.TotalCopies);
        Assert.Equal(1, book.AvailableCopies);
        Assert.Empty(book.Loans);
    }

    [Theory]
    [InlineData(101, SeedData.Member1Email, LoanState.Overdue, false)]
    [InlineData(102, SeedData.Member1Email, LoanState.Active, false)]
    [InlineData(103, SeedData.Member2Email, LoanState.Returned, false)]
    [InlineData(104, SeedData.Member2Email, LoanState.Active, true)]
    public async Task Kayitlarin_sahibi_ve_durumu_dogru_olmali(int sira, string eposta, LoanState durum, bool teslimiYaklasiyor)
    {
        var loan = await KayitAsync(sira);

        Assert.Equal(eposta, loan.Member.Email);
        Assert.Equal(durum, LoanRules.GetState(loan.Dates, Today));
        Assert.Equal(teslimiYaklasiyor, LoanRules.IsDueSoon(loan.Dates, Today));
    }

    [Fact]
    public async Task Iade_edilmis_kayitta_onaylayan_gorevli_yazmali()
    {
        var eposta = await OkuAsync(db => db.Loans
            .Where(l => l.Code == "LIB-2026-103")
            .Select(l => l.ReturnedByStaff!.Email)
            .SingleAsync());

        Assert.Equal(SeedData.StaffEmail, eposta);
    }

    [Fact]
    public async Task Tekrar_calisinca_hicbir_sey_cogalmamali()
    {
        var once = await SayilarAsync();

        await using (var scope = _services.CreateAsyncScope())
            await SeedData.InitializeAsync(scope.ServiceProvider);

        Assert.Equal(once, await SayilarAsync());
        Assert.Equal(3, await OkuAsync(db => db.Books.Where(b => b.Id == "B003").Select(b => b.AvailableCopies).SingleAsync()));
    }
}
