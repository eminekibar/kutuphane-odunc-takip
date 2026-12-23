namespace KutuphaneOdunc.Models;

// Ödünç işlemlerinin sonucu. Kural ihlalinde exception yerine Success = false ve bir mesaj döner.
public class OperationResult
{
    public bool Success { get; init; }
    public string Message { get; init; } = "";
    public Loan? Loan { get; init; }

    public static OperationResult Ok(string message, Loan? loan = null) =>
        new() { Success = true, Message = message, Loan = loan };

    public static OperationResult Fail(string message) =>
        new() { Success = false, Message = message };
}
