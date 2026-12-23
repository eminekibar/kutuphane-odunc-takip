namespace KutuphaneOdunc.Services;

// Oturumdaki kullanıcı. Servisler kullanıcı kimliğini parametre olarak almaz, sadece buradan okur;
// böylece arayüzden başka birinin kimliği gönderilemez.
public interface ICurrentUser
{
    Task<string?> GetUserIdAsync();
    Task<bool> IsInRoleAsync(string role);
    Task<string?> GetFullNameAsync();
    Task<string?> GetEmailAsync();
}
