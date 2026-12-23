using Microsoft.AspNetCore.Identity;

namespace KutuphaneOdunc.Services;

// Identity'nin kullanıcıya gösterilen hata mesajları (kayıt, şifre değiştirme vb.) varsayılan olarak İngilizce.
// Kod (error.Code) aynı kalıyor, sadece açıklama Türkçe.
public class TurkishIdentityErrorDescriber : IdentityErrorDescriber
{
    public override IdentityError DefaultError() => Error(nameof(DefaultError), "Beklenmeyen bir hata oluştu.");
    public override IdentityError ConcurrencyFailure() => Error(nameof(ConcurrencyFailure), "Kayıt başka bir işlem tarafından değiştirildi. Sayfayı yenileyip tekrar deneyin.");
    public override IdentityError PasswordMismatch() => Error(nameof(PasswordMismatch), "Şifre yanlış.");
    public override IdentityError InvalidToken() => Error(nameof(InvalidToken), "Bağlantı geçersiz ya da süresi dolmuş.");
    public override IdentityError LoginAlreadyAssociated() => Error(nameof(LoginAlreadyAssociated), "Bu giriş yöntemi başka bir hesaba bağlı.");
    public override IdentityError InvalidUserName(string? userName) => Error(nameof(InvalidUserName), $"Kullanıcı adı geçersiz: {userName}");
    public override IdentityError InvalidEmail(string? email) => Error(nameof(InvalidEmail), $"E-posta adresi geçersiz: {email}");
    public override IdentityError DuplicateUserName(string userName) => Error(nameof(DuplicateUserName), $"{userName} adresiyle kayıtlı bir hesap zaten var.");
    public override IdentityError DuplicateEmail(string email) => Error(nameof(DuplicateEmail), $"{email} adresiyle kayıtlı bir hesap zaten var.");
    public override IdentityError InvalidRoleName(string? role) => Error(nameof(InvalidRoleName), $"Rol adı geçersiz: {role}");
    public override IdentityError DuplicateRoleName(string role) => Error(nameof(DuplicateRoleName), $"{role} rolü zaten var.");
    public override IdentityError UserAlreadyHasPassword() => Error(nameof(UserAlreadyHasPassword), "Bu hesabın zaten bir şifresi var.");
    public override IdentityError UserLockoutNotEnabled() => Error(nameof(UserLockoutNotEnabled), "Bu hesap için kilitleme açık değil.");
    public override IdentityError UserAlreadyInRole(string role) => Error(nameof(UserAlreadyInRole), $"Kullanıcı zaten {role} rolünde.");
    public override IdentityError UserNotInRole(string role) => Error(nameof(UserNotInRole), $"Kullanıcı {role} rolünde değil.");
    public override IdentityError PasswordTooShort(int length) => Error(nameof(PasswordTooShort), $"Şifre en az {length} karakter olmalıdır.");
    public override IdentityError PasswordRequiresUniqueChars(int uniqueChars) => Error(nameof(PasswordRequiresUniqueChars), $"Şifrede en az {uniqueChars} farklı karakter olmalıdır.");
    public override IdentityError PasswordRequiresNonAlphanumeric() => Error(nameof(PasswordRequiresNonAlphanumeric), "Şifrede en az bir özel karakter olmalıdır (ör. ! . * -).");
    public override IdentityError PasswordRequiresDigit() => Error(nameof(PasswordRequiresDigit), "Şifrede en az bir rakam olmalıdır.");
    public override IdentityError PasswordRequiresLower() => Error(nameof(PasswordRequiresLower), "Şifrede en az bir küçük harf olmalıdır.");
    public override IdentityError PasswordRequiresUpper() => Error(nameof(PasswordRequiresUpper), "Şifrede en az bir büyük harf olmalıdır.");
    public override IdentityError RecoveryCodeRedemptionFailed() => Error(nameof(RecoveryCodeRedemptionFailed), "Kurtarma kodu kullanılamadı.");

    private static IdentityError Error(string code, string description) => new() { Code = code, Description = description };
}
