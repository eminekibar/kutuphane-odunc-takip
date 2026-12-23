namespace KutuphaneOdunc.Models;

// Sayfalarda gösterilen ödünç kaydı. Durum ve kalan gün saklanmaz; sayfa bunları Dates ile LoanRules'tan hesaplar.
public record LoanView(
    string Code, string BookId, string BookTitle, string MemberName, string MemberEmail,
    DateTime BorrowedAt, DateTime DueAt, bool IsExtended, DateTime? ReturnedAt)
{
    public LoanDates Dates => new(BorrowedAt, DueAt, IsExtended, ReturnedAt);
}
