namespace KutuphaneOdunc.Models;

// Kitap detayındaki "Ödünç Al" butonunun durumu. Sayfa oturuma ve kitaba bakarak seçer, BookDetails gösterir.
// Buton pasifken de asıl kontrol ILoanService.BorrowAsync içinde yapılır; bu sadece kullanıcıya kolaylık.
public enum BorrowAvailability
{
    Available,
    SignInRequired,
    StaffAccount,
    AlreadyBorrowed,
    NoCopies
}
