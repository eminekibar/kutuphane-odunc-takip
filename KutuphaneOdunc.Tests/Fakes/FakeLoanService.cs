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

    public Task<OperationResult> BorrowAsync(string bookId, BorrowFormModel form) => throw new NotSupportedException();
    public Task<bool> HasOpenLoanAsync(string bookId) => throw new NotSupportedException();
    public Task<OperationResult> ReturnAsync(string code) => throw new NotSupportedException();
    public Task<IReadOnlyList<LoanView>> GetAllLoansAsync(LoanState? state = null, string? search = null) => throw new NotSupportedException();
    public Task<IReadOnlyList<LoanView>> GetOverdueLoansAsync() => throw new NotSupportedException();
}
