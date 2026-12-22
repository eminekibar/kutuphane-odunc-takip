namespace KutuphaneOdunc.Models;

// Ödev metnindeki örnek kayıt. Ödünç kurallarının (LoanRules) ihtiyaç duyduğu tarih ve durum bilgisi;
// veritabanından ve arayüzden bağımsız.
public record LoanDates(
    DateTime BorrowedAt, DateTime DueAt,
    bool IsExtended, DateTime? ReturnedAt);
