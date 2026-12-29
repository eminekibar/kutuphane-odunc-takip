namespace KutuphaneOdunc.Services;

// Ödünç alma, uzatma ve iadeden sonra sayfa Notify çağırır; menüdeki rozet Changed ile haber alıp sayıyı
// veritabanından yeniden okur. Scoped olduğu için sadece aynı bağlantıdaki bileşenlere ulaşır: başka bir
// kullanıcının yaptığı değişiklik bu menüye sayfa değişince ya da yenilenince yansır.
public class LoanNotifier
{
    public event Action? Changed;

    public void Notify() => Changed?.Invoke();
}
