/*
 * Dosya Adı: Helpers/ArchiveHelper.cs
 * Açıklama: Film ve kitap modüllerinde ortak kullanılan 0.5 adımlı puan yuvarlama,
 *           Türkçe filtre tarihi ayrıştırma ve esnek izlenme/okunma tarihi aralığı
 *           hesaplama kurallarını tek merkezde toplayan yardımcı sınıftır.
 */

using System.Globalization;

namespace MovieBookArchive.Helpers;

public static class ArchiveHelper
{
    public static readonly string[] TurkishMonths =
    {
        "Ocak", "Şubat", "Mart", "Nisan", "Mayıs", "Haziran",
        "Temmuz", "Ağustos", "Eylül", "Ekim", "Kasım", "Aralık"
    };

    // Değerlendirme ölçüt puanını 0.5 - 5.0 aralığında yarımşar adımlara yuvarlar
    public static double? ParseCriteriaScore(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var normalized = raw.Trim().Replace(',', '.');
        if (!double.TryParse(normalized, NumberStyles.Any, CultureInfo.InvariantCulture, out double val))
            return null;

        if (val <= 0) return null;
        if (val > 5.0) val = 5.0;
        return Math.Round(val * 2, MidpointRounding.AwayFromZero) / 2.0;
    }

    // Filtre kutusuna girilen GG.AA.YYYY veya YYYY-AA-GG tarihini DateTime'a çevirir
    public static DateTime? ParseTurkishFilterDate(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var formats = new[] { "dd.MM.yyyy", "d.M.yyyy", "yyyy-MM-dd" };
        if (DateTime.TryParseExact(raw.Trim(), formats, new CultureInfo("tr-TR"), DateTimeStyles.None, out var dt))
            return dt.Date;
        return null;
    }

    // "2024", "Mayıs 2024" veya "12 Mayıs 2024" biçimindeki esnek tarihleri başlangıç-bitiş aralığına dönüştürür
    public static (DateTime Start, DateTime End)? ParseFlexibleDateRange(string? rawDate)
    {
        if (string.IsNullOrWhiteSpace(rawDate)) return null;

        if (DateTime.TryParseExact(rawDate.Trim(), new[] { "yyyy-MM-dd", "dd.MM.yyyy" }, CultureInfo.InvariantCulture, DateTimeStyles.None, out var exact))
            return (exact.Date, exact.Date);

        int? year = null, month = null, day = null;
        var tokens = rawDate.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        foreach (var tk in tokens)
        {
            int monthIdx = Array.FindIndex(TurkishMonths, m => m.Equals(tk, StringComparison.OrdinalIgnoreCase));
            if (monthIdx >= 0) month = monthIdx + 1;
            else if (tk.Length == 4 && int.TryParse(tk, out int yVal)) year = yVal;
            else if (tk.Length <= 2 && int.TryParse(tk, out int dVal) && dVal >= 1 && dVal <= 31) day = dVal;
        }

        if (!year.HasValue) return null;
        if (!month.HasValue) return (new DateTime(year.Value, 1, 1), new DateTime(year.Value, 12, 31));
        if (!day.HasValue)
        {
            int lastDay = DateTime.DaysInMonth(year.Value, month.Value);
            return (new DateTime(year.Value, month.Value, 1), new DateTime(year.Value, month.Value, lastDay));
        }

        try
        {
            var dt = new DateTime(year.Value, month.Value, day.Value);
            return (dt, dt);
        }
        catch
        {
            return null;
        }
    }
}