namespace KutuphaneOdunc.Models;

public enum LoanAccessStatus
{
    Found,
    NotFound,
    Forbidden
}

// Tek bir kaydı okuma isteğinin sonucu. Loan yalnızca Found durumunda dolu.
public record LoanAccess(LoanAccessStatus Status, LoanView? Loan = null);
