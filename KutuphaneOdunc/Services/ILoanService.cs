using KutuphaneOdunc.Models;

namespace KutuphaneOdunc.Services;

// Ödünç kuralları. Kural ihlalinde exception fırlatılmaz, Success = false olan bir OperationResult döner.
public interface ILoanService
{
    // Üye
    Task<OperationResult> BorrowAsync(string bookId, BorrowFormModel form);
    Task<OperationResult> ExtendAsync(string code);
    Task<IReadOnlyList<LoanView>> GetMyLoansAsync();
    Task<bool> HasOpenLoanAsync(string bookId);
    Task<LoanAccess> GetLoanAsync(string code);

    // Görevli. Her metot rolü içeride yeniden kontrol eder; görevli olmayana kayıt dönmez.
    Task<OperationResult> ReturnAsync(string code);
    Task<IReadOnlyList<LoanView>> GetAllLoansAsync(LoanState? state = null, string? search = null);
    Task<IReadOnlyList<LoanView>> GetOverdueLoansAsync();
}
