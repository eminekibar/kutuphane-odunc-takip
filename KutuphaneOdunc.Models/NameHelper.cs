namespace KutuphaneOdunc.Models;

public static class NameHelper
{
    // Avatar için baş harfler: ilk ve son kelimenin ilk harfi.
    public static string GetInitials(string fullName)
    {
        var words = fullName.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (words.Length == 0)
            return "";

        var first = ToUpperTurkish(words[0][0]);
        return words.Length == 1 ? $"{first}" : $"{first}{ToUpperTurkish(words[^1][0])}";
    }

    // char.ToUpper o anki dil ayarına göre çalışır; sunucu İngilizceyse "i" → "I" olur.
    // Sonuç dil ayarından bağımsız olsun diye Türkçe i/ı elle çevrilir.
    private static char ToUpperTurkish(char c) => c switch
    {
        'i' => 'İ',
        'ı' => 'I',
        _ => char.ToUpperInvariant(c)
    };
}
