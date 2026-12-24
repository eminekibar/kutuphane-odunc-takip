using System.Globalization;

namespace KutuphaneOdunc.Services;

// Türkçe büyük/küçük harf duyarsız metin araması: "istanbul" araması "İstanbul"u bulur.
public static class TurkishText
{
    private static readonly CompareInfo Turkish = new CultureInfo("tr-TR").CompareInfo;

    // Türkçede "I" ile "i" aynı harf sayılmadığı için "lib" araması "LIB-2026-101"i bulamazdı;
    // kodlar ve yabancı adlar için dilden bağımsız karşılaştırma da deneniyor.
    public static bool Contains(string value, string text) =>
        Turkish.IndexOf(value, text, CompareOptions.IgnoreCase) >= 0
        || value.Contains(text, StringComparison.OrdinalIgnoreCase);
}
