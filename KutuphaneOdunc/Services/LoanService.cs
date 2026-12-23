using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Linq.Expressions;
using KutuphaneOdunc.Data;
using KutuphaneOdunc.Models;
using Microsoft.EntityFrameworkCore;

namespace KutuphaneOdunc.Services;

public class LoanService : ILoanService
{
    private const int LoanDays = 14;
    private const int ExtensionDays = 7;
    private const int FirstSequence = 101;

    private const string LoanNotFound = "Kayıt bulunamadı.";

    private static readonly CompareInfo Turkish = new CultureInfo("tr-TR").CompareInfo;

    private static readonly Expression<Func<Loan, LoanView>> ToView = l => new LoanView(
        l.Code, l.BookId, l.Book.Title, l.Member.FullName, l.Member.Email ?? "",
        l.BorrowedAt, l.DueAt, l.IsExtended, l.ReturnedAt);

    private readonly IDbContextFactory<ApplicationDbContext> _factory;
    private readonly ICurrentUser _currentUser;
    private readonly TimeProvider _time;

    public LoanService(IDbContextFactory<ApplicationDbContext> factory, ICurrentUser currentUser, TimeProvider time)
    {
        _factory = factory;
        _currentUser = currentUser;
        _time = time;
    }

    private DateTime Today => _time.GetLocalNow().Date;

    public async Task<OperationResult> BorrowAsync(string bookId, BorrowFormModel form)
    {
        var userId = await _currentUser.GetUserIdAsync();
        if (userId is null || !await _currentUser.IsInRoleAsync(Roles.Member))
            return OperationResult.Fail("Ödünç almak için üye hesabıyla giriş yapın.");

        // Form tarayıcıda da doğrulanıyor; kayıt sunucudaki bu kontrol geçmeden yapılmaz.
        if (!Validator.TryValidateObject(form, new ValidationContext(form), null, validateAllProperties: true))
            return OperationResult.Fail("Form bilgileri geçersiz.");

        await using var db = await _factory.CreateDbContextAsync();

        if (!await db.Books.AnyAsync(b => b.Id == bookId))
            return OperationResult.Fail("Kitap bulunamadı.");

        if (await db.Loans.AnyAsync(l => l.BookId == bookId && l.MemberId == userId && l.ReturnedAt == null))
            return OperationResult.Fail("Bu kitap için iade edilmemiş bir ödünç kaydınız var.");

        if (!await TryTakeCopyAsync(db, bookId))
            return OperationResult.Fail("Bu kitabın şu anda ödünç alınabilir kopyası yok.");

        var today = Today;
        var loan = new Loan
        {
            Code = await NextCodeAsync(db, today.Year),
            BookId = bookId,
            MemberId = userId,
            BorrowedAt = today,
            DueAt = today.AddDays(LoanDays)
        };
        db.Loans.Add(loan);
        await db.SaveChangesAsync();

        return OperationResult.Ok($"Kitap ödünç alındı. Ödünç kodunuz: {loan.Code}", loan);
    }

    public async Task<OperationResult> ExtendAsync(string code)
    {
        var userId = await _currentUser.GetUserIdAsync();
        await using var db = await _factory.CreateDbContextAsync();

        // Başkasının kaydı da "bulunamadı" sayılır; böyle bir kaydın var olduğu söylenmez.
        var loan = await db.Loans.SingleOrDefaultAsync(l => l.Code == code && l.MemberId == userId);
        if (loan is null)
            return OperationResult.Fail(LoanNotFound);

        var today = Today;
        if (!LoanRules.CanExtend(loan.Dates, today))
        {
            return OperationResult.Fail(LoanRules.GetState(loan.Dates, today) switch
            {
                LoanState.Returned => "İade edilmiş kaydın süresi uzatılamaz.",
                LoanState.Overdue => "Gecikmiş kaydın süresi uzatılamaz.",
                _ => "Bu kaydın süresi daha önce uzatıldı."
            });
        }

        loan.DueAt = loan.DueAt.AddDays(ExtensionDays);
        loan.IsExtended = true;
        await db.SaveChangesAsync();

        return OperationResult.Ok($"Süre {ExtensionDays} gün uzatıldı. Yeni teslim tarihi: {loan.DueAt:dd.MM.yyyy}", loan);
    }

    public async Task<IReadOnlyList<LoanView>> GetMyLoansAsync()
    {
        var userId = await _currentUser.GetUserIdAsync();
        await using var db = await _factory.CreateDbContextAsync();

        return await db.Loans
            .Where(l => l.MemberId == userId)
            .OrderBy(l => l.DueAt).ThenBy(l => l.Id)
            .Select(ToView)
            .ToListAsync();
    }

    public async Task<bool> HasOpenLoanAsync(string bookId)
    {
        var userId = await _currentUser.GetUserIdAsync();
        await using var db = await _factory.CreateDbContextAsync();

        return await db.Loans.AnyAsync(l => l.BookId == bookId && l.MemberId == userId && l.ReturnedAt == null);
    }

    public async Task<LoanAccess> GetLoanAsync(string code)
    {
        await using var db = await _factory.CreateDbContextAsync();

        var ownerId = await db.Loans.Where(l => l.Code == code).Select(l => l.MemberId).SingleOrDefaultAsync();
        if (ownerId is null)
            return new LoanAccess(LoanAccessStatus.NotFound);

        // Yetki yoksa kaydın hiçbir alanı okunmaz ve döndürülmez.
        if (ownerId != await _currentUser.GetUserIdAsync() && !await _currentUser.IsInRoleAsync(Roles.Staff))
            return new LoanAccess(LoanAccessStatus.Forbidden);

        return new LoanAccess(LoanAccessStatus.Found, await db.Loans.Where(l => l.Code == code).Select(ToView).SingleAsync());
    }

    public async Task<OperationResult> ReturnAsync(string code)
    {
        if (!await _currentUser.IsInRoleAsync(Roles.Staff))
            return OperationResult.Fail("Bu işlem için görevli yetkisi gerekir.");

        await using var db = await _factory.CreateDbContextAsync();

        var loan = await db.Loans.Include(l => l.Book).SingleOrDefaultAsync(l => l.Code == code);
        if (loan is null)
            return OperationResult.Fail(LoanNotFound);

        if (loan.ReturnedAt is not null)
            return OperationResult.Fail("Bu kayıt zaten iade edilmiş; kopya sayısı değişmedi.");

        loan.ReturnedAt = Today;
        loan.ReturnedByStaffId = await _currentUser.GetUserIdAsync();
        loan.Book.AvailableCopies = Math.Min(loan.Book.TotalCopies, loan.Book.AvailableCopies + 1);
        await db.SaveChangesAsync();

        return OperationResult.Ok(
            $"İade alındı. {loan.Book.Title} için kullanılabilir kopya: {loan.Book.AvailableCopies}.", loan);
    }

    public async Task<IReadOnlyList<LoanView>> GetAllLoansAsync(LoanState? state = null, string? search = null)
    {
        if (!await _currentUser.IsInRoleAsync(Roles.Staff))
            return [];

        await using var db = await _factory.CreateDbContextAsync();
        var loans = await FilterByState(db.Loans, state, Today)
            .OrderByDescending(l => l.BorrowedAt).ThenByDescending(l => l.Id)
            .Select(ToView)
            .ToListAsync();

        // SQLite İ/i ve I/ı eşleşmesini bilmediği için metin araması bellekte yapılıyor.
        var text = search?.Trim();
        if (string.IsNullOrEmpty(text))
            return loans;

        return loans.Where(l => Contains(l.Code, text) || Contains(l.BookTitle, text) || Contains(l.MemberName, text)).ToList();
    }

    public async Task<IReadOnlyList<LoanView>> GetOverdueLoansAsync()
    {
        if (!await _currentUser.IsInRoleAsync(Roles.Staff))
            return [];

        await using var db = await _factory.CreateDbContextAsync();

        // En çok geciken üstte.
        return await FilterByState(db.Loans, LoanState.Overdue, Today)
            .OrderBy(l => l.DueAt).ThenBy(l => l.Id)
            .Select(ToView)
            .ToListAsync();
    }

    // LoanRules.GetState'in veritabanında çalışan karşılığı.
    private static IQueryable<Loan> FilterByState(IQueryable<Loan> loans, LoanState? state, DateTime today) => state switch
    {
        LoanState.Returned => loans.Where(l => l.ReturnedAt != null),
        LoanState.Overdue => loans.Where(l => l.ReturnedAt == null && l.DueAt < today),
        LoanState.Active => loans.Where(l => l.ReturnedAt == null && l.DueAt >= today),
        _ => loans
    };

    // Kod büyük I ile yazılıyor (LIB); Türkçe karşılaştırmada "lib" onunla eşleşmediği için ikisi de deneniyor.
    private static bool Contains(string value, string text) =>
        Turkish.IndexOf(value, text, CompareOptions.IgnoreCase) >= 0
        || value.Contains(text, StringComparison.OrdinalIgnoreCase);

    // Kopyayı düşürür; kopya yoksa false döner. Değişiklik kayıtla birlikte SaveChanges'te yazılır.
    // Aynı anda gelen iki istek burada henüz ayrılmıyor; koşullu UPDATE'e #82'de çevrilecek.
    private static async Task<bool> TryTakeCopyAsync(ApplicationDbContext db, string bookId)
    {
        var book = await db.Books.SingleAsync(b => b.Id == bookId);
        if (book.AvailableCopies <= 0)
            return false;

        book.AvailableCopies--;
        return true;
    }

    // LIB-{yıl}-{sıra}. Sıra o yılın en büyük sırasının bir fazlası, yılın ilk kaydında 101.
    private static async Task<string> NextCodeAsync(ApplicationDbContext db, int year)
    {
        var prefix = $"LIB-{year}-";
        var codes = await db.Loans.Where(l => l.Code.StartsWith(prefix)).Select(l => l.Code).ToListAsync();
        var max = codes
            .Select(c => int.TryParse(c.AsSpan(prefix.Length), out var sequence) ? sequence : 0)
            .Append(FirstSequence - 1)
            .Max();

        return $"{prefix}{max + 1}";
    }
}
