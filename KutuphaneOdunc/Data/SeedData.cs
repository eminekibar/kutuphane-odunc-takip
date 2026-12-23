using System.Text.Json;
using KutuphaneOdunc.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace KutuphaneOdunc.Data;

// Uygulama açılırken eklenen örnek veri: roller, deneme hesapları, kitaplar ve ödünç kayıtları.
// Her adım "yoksa ekle" biçiminde olduğu için tekrar çalışınca hiçbir şey çoğalmaz.
public static class SeedData
{
    public const string Member1Email = "uye1@kutuphane.test";
    public const string Member2Email = "uye2@kutuphane.test";
    public const string StaffEmail = "gorevli@kutuphane.test";

    // Üç deneme hesabının ortak şifresi. Hesaplar kurgusal; şifre README'de de yazılı.
    public const string DemoPassword = "Kutuphane1!";

    // Çıktı klasörüne kopyalanıyor (bkz. KutuphaneOdunc.csproj).
    private static readonly string BooksPath = Path.Combine(AppContext.BaseDirectory, "Data", "Seed", "books.json");

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static async Task InitializeAsync(IServiceProvider services)
    {
        var db = services.GetRequiredService<ApplicationDbContext>();
        var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();
        var today = services.GetRequiredService<TimeProvider>().GetLocalNow().Date;

        await AddRoleAsync(roleManager, Roles.Member);
        await AddRoleAsync(roleManager, Roles.Staff);

        var member1 = await AddUserAsync(userManager, Member1Email, "Deniz Yılmaz", Roles.Member);
        var member2 = await AddUserAsync(userManager, Member2Email, "Can Aydın", Roles.Member);
        var staff = await AddUserAsync(userManager, StaffEmail, "Selin Kaya", Roles.Staff);

        await AddBooksAsync(db);
        await AddLoansAsync(db, member1.Id, member2.Id, staff.Id, today);
    }

    private static async Task AddRoleAsync(RoleManager<IdentityRole> roleManager, string name)
    {
        if (!await roleManager.RoleExistsAsync(name))
            EnsureSucceeded(await roleManager.CreateAsync(new IdentityRole(name)));
    }

    private static async Task<ApplicationUser> AddUserAsync(
        UserManager<ApplicationUser> userManager, string email, string fullName, string role)
    {
        var user = await userManager.FindByEmailAsync(email);
        if (user is null)
        {
            user = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = true, FullName = fullName };
            EnsureSucceeded(await userManager.CreateAsync(user, DemoPassword));
        }

        if (!await userManager.IsInRoleAsync(user, role))
            EnsureSucceeded(await userManager.AddToRoleAsync(user, role));

        return user;
    }

    private static async Task AddBooksAsync(ApplicationDbContext db)
    {
        if (await db.Categories.AnyAsync())
            return;

        await using var stream = File.OpenRead(BooksPath);
        var rows = await JsonSerializer.DeserializeAsync<List<BookRow>>(stream, JsonOptions) ?? [];

        var categories = rows.Select(r => r.Category).Distinct()
            .ToDictionary(name => name, name => new Category { Name = name });

        db.Books.AddRange(rows.Select(r => new Book
        {
            Id = r.Id,
            Title = r.Title,
            Author = r.Author,
            Category = categories[r.Category],
            Publisher = r.Publisher,
            PublicationYear = r.PublicationYear,
            CoverUrl = r.CoverUrl,
            TotalCopies = r.TotalCopies,
            AvailableCopies = r.TotalCopies
        }));
        await db.SaveChangesAsync();
    }

    // Tarihler bugüne göre hesaplanır; veritabanı hangi gün oluşturulursa oluşturulsun 101 gecikmiş,
    // 104 teslimi yaklaşan kayıt olur. Son kopya denemesi için B005'e (1 kopya) kayıt konmaz.
    private static async Task AddLoansAsync(
        ApplicationDbContext db, string member1Id, string member2Id, string staffId, DateTime today)
    {
        if (await db.Loans.AnyAsync())
            return;

        Loan[] loans =
        [
            // Gecikmiş
            new()
            {
                Code = $"LIB-{today.Year}-101", BookId = "B003", MemberId = member1Id,
                BorrowedAt = today.AddDays(-20), DueAt = today.AddDays(-6)
            },
            // Aktif
            new()
            {
                Code = $"LIB-{today.Year}-102", BookId = "B009", MemberId = member1Id,
                BorrowedAt = today.AddDays(-5), DueAt = today.AddDays(9)
            },
            // Uzatılmış ve iade edilmiş
            new()
            {
                Code = $"LIB-{today.Year}-103", BookId = "B014", MemberId = member2Id,
                BorrowedAt = today.AddDays(-30), DueAt = today.AddDays(-9), IsExtended = true,
                ReturnedAt = today.AddDays(-10), ReturnedByStaffId = staffId
            },
            // Teslimi yaklaşıyor
            new()
            {
                Code = $"LIB-{today.Year}-104", BookId = "B016", MemberId = member2Id,
                BorrowedAt = today.AddDays(-12), DueAt = today.AddDays(2)
            }
        ];
        db.Loans.AddRange(loans);

        foreach (var book in await db.Books.ToListAsync())
            book.AvailableCopies = book.TotalCopies - loans.Count(l => l.BookId == book.Id && l.ReturnedAt is null);

        // Kayıtlar ve kopya sayıları tek SaveChanges'te, yani aynı transaction'da kaydediliyor.
        await db.SaveChangesAsync();
    }

    private static void EnsureSucceeded(IdentityResult result)
    {
        if (!result.Succeeded)
            throw new InvalidOperationException(
                "Örnek veri eklenemedi: " + string.Join(" ", result.Errors.Select(e => e.Description)));
    }

    // books.json'daki bir satır. Dosyadaki availableCopies okunmuyor; kullanılabilir kopya kayıtlardan hesaplanıyor.
    private sealed record BookRow(
        string Id, string Title, string Author, string Category, string Publisher,
        int PublicationYear, string? CoverUrl, int TotalCopies);
}
