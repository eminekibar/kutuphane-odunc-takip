using KutuphaneOdunc.Data;
using KutuphaneOdunc.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace KutuphaneOdunc.Tests.Fakes;

// Bellekte, örnek verisi (SeedData) yüklenmiş bir SQLite veritabanı. Her test kendi veritabanını açar.
public sealed class TestDb : IAsyncDisposable
{
    private readonly SqliteConnection _connection;
    private readonly ServiceProvider _services;

    private TestDb(SqliteConnection connection, ServiceProvider services)
    {
        _connection = connection;
        _services = services;
    }

    public IDbContextFactory<ApplicationDbContext> Factory =>
        _services.GetRequiredService<IDbContextFactory<ApplicationDbContext>>();

    public ApplicationUser Uye1 { get; private set; } = null!;
    public ApplicationUser Uye2 { get; private set; } = null!;
    public ApplicationUser Gorevli { get; private set; } = null!;

    public static async Task<TestDb> OlusturAsync(TimeProvider time)
    {
        // Bellekteki veritabanı bağlantı kapanınca silindiği için bağlantı test boyunca açık kalıyor.
        var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(time);
        services.AddDbContextFactory<ApplicationDbContext>(options => options.UseSqlite(connection));
        services.AddIdentityCore<ApplicationUser>()
            .AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<ApplicationDbContext>();
        // Şifre hash'i bilerek yavaş; testlerde şifre denenmediği için tekrar sayısı düşürülüyor.
        services.Configure<PasswordHasherOptions>(options => options.IterationCount = 1000);

        var testDb = new TestDb(connection, services.BuildServiceProvider());

        await using var scope = testDb._services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.Database.MigrateAsync();
        await SeedData.InitializeAsync(scope.ServiceProvider);

        testDb.Uye1 = await db.Users.SingleAsync(u => u.Email == SeedData.Member1Email);
        testDb.Uye2 = await db.Users.SingleAsync(u => u.Email == SeedData.Member2Email);
        testDb.Gorevli = await db.Users.SingleAsync(u => u.Email == SeedData.StaffEmail);
        return testDb;
    }

    // Yeni bir context ile okur; sonuç servisin bellekteki nesnesinden değil veritabanından gelir.
    public async Task<Loan> KayitAsync(string kod)
    {
        await using var db = await Factory.CreateDbContextAsync();
        return await db.Loans.SingleAsync(l => l.Code == kod);
    }

    public async Task<int> KayitSayisiAsync()
    {
        await using var db = await Factory.CreateDbContextAsync();
        return await db.Loans.CountAsync();
    }

    public async Task<int> KopyaAsync(string kitapId)
    {
        await using var db = await Factory.CreateDbContextAsync();
        return await db.Books.Where(b => b.Id == kitapId).Select(b => b.AvailableCopies).SingleAsync();
    }

    public async ValueTask DisposeAsync()
    {
        await _services.DisposeAsync();
        await _connection.DisposeAsync();
    }
}
