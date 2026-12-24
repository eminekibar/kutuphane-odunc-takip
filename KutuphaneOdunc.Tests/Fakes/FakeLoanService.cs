using KutuphaneOdunc.Models;
using KutuphaneOdunc.Services;

namespace KutuphaneOdunc.Tests.Fakes;

// Sayfa testleri için: verilen kayıtları döndürür, kuralları kontrol etmez (onlar LoanServiceTests'te).
public class FakeLoanService : ILoanService
{
    public List<LoanView> Kayitlar { get; } = new();

    // Verilirse uzatma isteği kayda dokunmadan bu sonucu döndürür.
    public OperationResult? UzatmaSonucu { get; set; }

    public LoanAccessStatus Erisim { get; set; } = LoanAccessStatus.Found;

    public bool HataVer { get; set; }

    public Task<IReadOnlyList<LoanView>> GetMyLoansAsync() => HataVer
        ? Task.FromException<IReadOnlyList<LoanView>>(new InvalidOperationException("Veritabanına ulaşılamadı."))
        : Task.FromResult<IReadOnlyList<LoanView>>(Kayitlar.ToList());

    public Task<LoanAccess> GetLoanAsync(string code) => Task.FromResult(Erisim == LoanAccessStatus.Found
        ? new LoanAccess(Erisim, Kayitlar.Single(l => l.Code == code))
        : new LoanAccess(Erisim));

    public Task<OperationResult> ExtendAsync(string code)
    {
        if (UzatmaSonucu is not null)
            return Task.FromResult(UzatmaSonucu);

        var i = Kayitlar.FindIndex(l => l.Code == code);
        Kayitlar[i] = Kayitlar[i] with { DueAt = Kayitlar[i].DueAt.AddDays(7), IsExtended = true };
        return Task.FromResult(OperationResult.Ok("Süre 7 gün uzatıldı."));
    }

    // Verilirse ödünç isteği buna yönlendirilir (kitap detay sayfası testleri kopya sayısını kendisi düşürür).
    public Func<string, BorrowFormModel, OperationResult>? Odunc { get; set; }

    public Task<OperationResult> BorrowAsync(string bookId, BorrowFormModel form) =>
        Odunc is null ? throw new NotSupportedException() : Task.FromResult(Odunc(bookId, form));

    public Task<bool> HasOpenLoanAsync(string bookId) =>
        Task.FromResult(Kayitlar.Any(l => l.BookId == bookId && l.ReturnedAt is null));
    // Görevli metotları. Durum bu tarihe göre hesaplanır; sayfa testleri FixedTimeProvider ile aynı günü verir.
    public DateTime Bugun { get; set; } = DateTime.Today;

    // Verilirse iade isteği kayda dokunmadan bu sonucu döndürür.
    public OperationResult? IadeSonucu { get; set; }

    public List<string> IadeIstekleri { get; } = new();

    public Task<OperationResult> ReturnAsync(string code)
    {
        IadeIstekleri.Add(code);
        if (IadeSonucu is not null)
            return Task.FromResult(IadeSonucu);

        var i = Kayitlar.FindIndex(l => l.Code == code);
        Kayitlar[i] = Kayitlar[i] with { ReturnedAt = Bugun };
        return Task.FromResult(OperationResult.Ok($"İade alındı. {Kayitlar[i].BookTitle} için kullanılabilir kopya: 1."));
    }

    public Task<IReadOnlyList<LoanView>> GetAllLoansAsync(LoanState? state = null, string? search = null) =>
        Task.FromResult<IReadOnlyList<LoanView>>(Kayitlar
            .Where(l => state is null || LoanRules.GetState(l.Dates, Bugun) == state)
            .Where(l => string.IsNullOrWhiteSpace(search) || TurkishText.Contains(l.Code, search) || TurkishText.Contains(l.BookTitle, search) || TurkishText.Contains(l.MemberName, search))
            .ToList());

    public Task<IReadOnlyList<LoanView>> GetOverdueLoansAsync() => HataVer
        ? Task.FromException<IReadOnlyList<LoanView>>(new InvalidOperationException("Veritabanına ulaşılamadı."))
        : Task.FromResult<IReadOnlyList<LoanView>>(Kayitlar
            .Where(l => LoanRules.GetState(l.Dates, Bugun) == LoanState.Overdue)
            .OrderBy(l => l.DueAt)
            .ToList());
}
