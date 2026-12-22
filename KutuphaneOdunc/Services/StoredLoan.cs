using KutuphaneOdunc.Models;

namespace KutuphaneOdunc.Services;

// Ödünç kaydının localStorage'daki biçimi. Vizedeki alan adlarıyla aynı; tarayıcıda kayıtlı eski veriler
// okunmaya devam ediyor. Loan sınıfı veritabanına göre değiştiği için (Code, MemberId, BorrowedAt, ...)
// LibraryState kayıtları bu sınıfa çevirerek saklıyor. Ödünç kayıtları veritabanına taşınınca (#81, #84) kalkacak.
public record StoredLoan(
    string Id, string BookId, string BorrowerName, string Email,
    DateTime BorrowDate, DateTime DueDate, DateTime? ReturnedAt, bool IsExtended)
{
    public static StoredLoan From(Loan loan) => new(
        loan.Code, loan.BookId, loan.Member?.FullName ?? "", loan.Member?.Email ?? "",
        loan.BorrowedAt, loan.DueAt, loan.ReturnedAt, loan.IsExtended);

    public Loan ToLoan() => new()
    {
        Code = Id,
        BookId = BookId,
        Member = new ApplicationUser { FullName = BorrowerName, Email = Email },
        BorrowedAt = BorrowDate,
        DueAt = DueDate,
        ReturnedAt = ReturnedAt,
        IsExtended = IsExtended
    };
}
