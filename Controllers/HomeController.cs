/*
 * Dosya Adı: Controllers/HomeController.cs
 * Açıklama: Ziyaretçiler için tanıtım/karşılama ekranını, oturum açmış kullanıcılar için ise
 *           kişisel ajanda özetini (rastgele replik/alıntı, etkileşimli takvim, geçen yıl bugün,
 *           dönem istatistikleri ve aylık grafik verileri) hazırlayan ana denetleyicidir.
 */

using System.Globalization;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MovieBookArchive.Models;

namespace MovieBookArchive.Controllers;

[AllowAnonymous]
public class HomeController : Controller
{
    private readonly AppDbContext _context;

    private static readonly string[] TurkishMonths =
    {
        "Ocak", "Şubat", "Mart", "Nisan", "Mayıs", "Haziran",
        "Temmuz", "Ağustos", "Eylül", "Ekim", "Kasım", "Aralık"
    };

    public HomeController(AppDbContext context)
    {
        _context = context;
    }

    // Aktif oturum çerezinden kullanıcının veritabanı ID'sini okur
    private int? GetCurrentUserId()
    {
        var claimVal = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        return int.TryParse(claimVal, out int userId) ? userId : null;
    }

    // Kitap tablosunda metin (string) olarak tutulan CreatedAt alanını güvenli biçimde DateTime'a çevirir
    private static DateTime? ParseCreatedDate(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        if (DateTime.TryParse(raw.Trim(), CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt))
            return dt;
        if (DateTime.TryParse(raw.Trim(), new CultureInfo("tr-TR"), DateTimeStyles.None, out var trDt))
            return trDt;
        return null;
    }

    // Kitap hedef kitle kodunu (Y / G / C) veya tam metnini (Genel Okur / Gençlik / Çocuk) denetler
    private static bool MatchesAudience(string? rawAudience, string code, string keyword)
    {
        if (string.IsNullOrWhiteSpace(rawAudience)) return false;
        var val = rawAudience.Trim();
        return val.Equals(code, StringComparison.OrdinalIgnoreCase) ||
               val.Contains(keyword, StringComparison.OrdinalIgnoreCase);
    }

    // Ana sayfayı oturum durumuna göre ziyaretçi karşılama veya kişisel ajanda görünümüyle yükler
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        if (User.Identity == null || !User.Identity.IsAuthenticated)
        {
            return View();
        }

        var currentUserId = GetCurrentUserId();
        var userCountry = User.FindFirst("UserCountry")?.Value ?? "Türkiye (TR)";

        // Veri izolasyonu: Yalnızca oturum açan kullanıcıya ait film ve kitaplar çekilir
        var myMovies = currentUserId.HasValue
            ? await _context.Movies
                .Include(m => m.MediaImages)
                .Where(m => m.CreatedByUserId == currentUserId.Value)
                .ToListAsync()
            : new List<Movie>();

        var myBooks = currentUserId.HasValue
            ? await _context.Books
                .Include(b => b.MediaImages)
                .Where(b => b.CreatedByUserId == currentUserId.Value)
                .ToListAsync()
            : new List<Book>();

        var parsedBooks = myBooks
            .Select(b => new { Book = b, Created = ParseCreatedDate(b.CreatedAt) })
            .ToList();

        // 1. Günlük ilham kutusu için film repliklerini ve kitap alıntılarını JSON olarak hazırlar
        ViewBag.MovieQuotesJson = JsonSerializer.Serialize(ExtractMovieQuotes(myMovies));
        ViewBag.BookQuotesJson = JsonSerializer.Serialize(ExtractBookQuotes(myBooks));

        // 2. Son eklenen eser kapaklarını ve en güncel 3'er kaydı belirler
        var latestMovie = myMovies
            .OrderByDescending(m => m.CreatedAt ?? DateTime.MinValue)
            .ThenByDescending(m => m.Id)
            .FirstOrDefault();

        var latestBook = parsedBooks
            .OrderByDescending(x => x.Created ?? DateTime.MinValue)
            .ThenByDescending(x => x.Book.Id)
            .Select(x => x.Book)
            .FirstOrDefault();

        ViewBag.LatestMovie = latestMovie;
        ViewBag.LatestMoviePoster = latestMovie?.MediaImages.OrderByDescending(i => i.IsPrimary).FirstOrDefault()?.ImagePath ?? latestMovie?.CoverImage;
        ViewBag.LatestBook = latestBook;
        ViewBag.LatestBookCover = latestBook?.MediaImages.OrderByDescending(i => i.IsPrimary).FirstOrDefault()?.ImagePath ?? latestBook?.CoverImage;

        ViewBag.RecentMovies = myMovies
            .OrderByDescending(m => m.CreatedAt ?? DateTime.MinValue)
            .ThenByDescending(m => m.Id)
            .Take(3)
            .ToList();

        ViewBag.RecentBooks = parsedBooks
            .OrderByDescending(x => x.Created ?? DateTime.MinValue)
            .ThenByDescending(x => x.Book.Id)
            .Select(x => x.Book)
            .Take(3)
            .ToList();

        // 3. Etkileşimli ajanda takvimini ve "Geçen Yıl Bugün" anılarını oluşturur
        PopulateCalendarData(myMovies, parsedBooks.Select(x => (x.Book, x.Created)).ToList());

        // 4. "Sayılarla Arşivim" tablosu ve 12 aylık çubuk grafik verilerini hesaplar
        PopulateArchiveStatistics(myMovies, parsedBooks.Select(x => (x.Book, x.Created)).ToList(), userCountry);

        return View();
    }

    // Filmlerin JSON veya düz metin formatındaki replik kayıtlarını ayrıştırır
    private static List<object> ExtractMovieQuotes(List<Movie> movies)
    {
        var quotes = new List<object>();
        foreach (var m in movies.Where(x => !string.IsNullOrWhiteSpace(x.MemorableQuote)))
        {
            try
            {
                using var doc = JsonDocument.Parse(m.MemorableQuote!);
                if (doc.RootElement.ValueKind == JsonValueKind.Array)
                {
                    foreach (var item in doc.RootElement.EnumerateArray())
                    {
                        var type = item.TryGetProperty("type", out var tProp) ? tProp.GetString() : "QUOTE";
                        var text = item.TryGetProperty("text", out var txtProp) ? txtProp.GetString() : null;
                        var speaker = item.TryGetProperty("speaker", out var spProp) ? spProp.GetString() : null;
                        if (type == "QUOTE" && !string.IsNullOrWhiteSpace(text))
                        {
                            quotes.Add(new { text, speaker = speaker ?? "", source = m.OriginalTitle, id = m.Id });
                        }
                    }
                }
            }
            catch
            {
                // Eski düz metin kayıtlarıyla geriye dönük uyumluluk sağlar
                quotes.Add(new { text = m.MemorableQuote!, speaker = "", source = m.OriginalTitle, id = m.Id });
            }
        }
        return quotes;
    }

    // Kitapların JSON veya düz metin formatındaki alıntı ve sayfa bilgilerini ayrıştırır
    private static List<object> ExtractBookQuotes(List<Book> books)
    {
        var quotes = new List<object>();
        foreach (var b in books.Where(x => !string.IsNullOrWhiteSpace(x.MemorableQuote)))
        {
            try
            {
                using var doc = JsonDocument.Parse(b.MemorableQuote!);
                if (doc.RootElement.ValueKind == JsonValueKind.Array)
                {
                    foreach (var item in doc.RootElement.EnumerateArray())
                    {
                        var type = item.TryGetProperty("type", out var tProp) ? tProp.GetString() : "QUOTE";
                        var text = item.TryGetProperty("text", out var txtProp) ? txtProp.GetString() : null;
                        var page = item.TryGetProperty("page", out var pProp) ? pProp.GetString() : null;
                        if (type == "QUOTE" && !string.IsNullOrWhiteSpace(text))
                        {
                            quotes.Add(new { text, author = b.AuthorName ?? "", source = b.Title, page = page ?? "", id = b.Id });
                        }
                    }
                }
            }
            catch
            {
                quotes.Add(new { text = b.MemorableQuote!, author = b.AuthorName ?? "", source = b.Title, page = "", id = b.Id });
            }
        }
        return quotes;
    }

    // Eserlerin arşive eklenme tarihlerine göre takvim noktalarını ve tam 1 yıl önceki kayıtları eşler
    private void PopulateCalendarData(List<Movie> movies, List<(Book Book, DateTime? Created)> books)
    {
        var today = DateTime.Today;
        var lastYearDate = today.AddYears(-1);
        var calendarEvents = new Dictionary<string, List<object>>();
        var lastYearTodayItems = new List<object>();

        foreach (var m in movies.Where(x => x.CreatedAt.HasValue))
        {
            var cd = m.CreatedAt!.Value;
            var key = $"{cd.Year}-{cd.Month:D2}-{cd.Day:D2}";
            if (!calendarEvents.ContainsKey(key)) calendarEvents[key] = new List<object>();
            calendarEvents[key].Add(new { type = "MOVIE", title = m.OriginalTitle, url = $"/Movie/Details/{m.Id}" });

            if (cd.Year == lastYearDate.Year && cd.Month == lastYearDate.Month && cd.Day == lastYearDate.Day)
            {
                lastYearTodayItems.Add(new { type = "MOVIE", title = m.OriginalTitle, url = $"/Movie/Details/{m.Id}" });
            }
        }

        foreach (var item in books.Where(x => x.Created.HasValue))
        {
            var cd = item.Created!.Value;
            var key = $"{cd.Year}-{cd.Month:D2}-{cd.Day:D2}";
            if (!calendarEvents.ContainsKey(key)) calendarEvents[key] = new List<object>();
            calendarEvents[key].Add(new { type = "BOOK", title = item.Book.Title, url = $"/Book/Details/{item.Book.Id}" });

            if (cd.Year == lastYearDate.Year && cd.Month == lastYearDate.Month && cd.Day == lastYearDate.Day)
            {
                lastYearTodayItems.Add(new { type = "BOOK", title = item.Book.Title, url = $"/Book/Details/{item.Book.Id}" });
            }
        }

        ViewBag.CalendarEventsJson = JsonSerializer.Serialize(calendarEvents);
        ViewBag.LastYearTodayJson = JsonSerializer.Serialize(lastYearTodayItems);
        ViewBag.LastYearNumber = lastYearDate.Year;
    }

    // Bu Ay / Bu Yıl / Tüm Zamanlar sayılarını, kategori kırılımlarını (Yerli-Yabancı-Animasyon) ve 12 aylık grafiği hesaplar
    private void PopulateArchiveStatistics(List<Movie> myMovies, List<(Book Book, DateTime? Created)> parsedBooks, string userCountry)
    {
        var today = DateTime.Today;
        var currentYear = today.Year;
        var currentMonth = today.Month;
        var myBooks = parsedBooks.Select(x => x.Book).ToList();

        bool HasMovieNote(Movie m) => !string.IsNullOrWhiteSpace(m.PersonalReview) || !string.IsNullOrWhiteSpace(m.MemorableQuote) || !string.IsNullOrWhiteSpace(m.ShortSummary);
        bool HasBookNote(Book b) => !string.IsNullOrWhiteSpace(b.PersonalReview) || !string.IsNullOrWhiteSpace(b.MemorableQuote) || !string.IsNullOrWhiteSpace(b.ShortSummary);

        // İş Kuralı: Kullanıcının profilindeki ülke bilgisine göre filmler Yerli/Yabancı/Animasyon olarak ayrılır
        object BuildPeriodBreakdown(string label, List<Movie> mList, List<Book> bList)
        {
            return new
            {
                label,
                foreignMovies = mList.Count(m => m.PageCode != "A" && (m.Country == null || !m.Country.Contains(userCountry))),
                localMovies = mList.Count(m => m.PageCode != "A" && m.Country != null && m.Country.Contains(userCountry)),
                animationMovies = mList.Count(m => m.PageCode == "A"),
                generalBooks = bList.Count(b => MatchesAudience(b.TargetAudience, "Y", "Genel")),
                youthBooks = bList.Count(b => MatchesAudience(b.TargetAudience, "G", "Gençlik")),
                childrenBooks = bList.Count(b => MatchesAudience(b.TargetAudience, "C", "Çocuk"))
            };
        }

        var moviesThisYear = myMovies.Where(m => m.CreatedAt.HasValue && m.CreatedAt.Value.Year == currentYear).ToList();
        var moviesThisMonth = moviesThisYear.Where(m => m.CreatedAt!.Value.Month == currentMonth).ToList();

        var booksThisYearParsed = parsedBooks.Where(x => x.Created.HasValue && x.Created.Value.Year == currentYear).ToList();
        var booksThisYear = booksThisYearParsed.Select(x => x.Book).ToList();
        var booksThisMonth = booksThisYearParsed.Where(x => x.Created!.Value.Month == currentMonth).Select(x => x.Book).ToList();

        ViewBag.MonthMovieCount = moviesThisMonth.Count;
        ViewBag.MonthBookCount = booksThisMonth.Count;
        ViewBag.MonthNoteCount = moviesThisMonth.Count(HasMovieNote) + booksThisMonth.Count(HasBookNote);

        ViewBag.YearMovieCount = moviesThisYear.Count;
        ViewBag.YearBookCount = booksThisYear.Count;
        ViewBag.YearNoteCount = moviesThisYear.Count(HasMovieNote) + booksThisYear.Count(HasBookNote);

        ViewBag.AllMovieCount = myMovies.Count;
        ViewBag.AllBookCount = myBooks.Count;
        ViewBag.AllNoteCount = myMovies.Count(HasMovieNote) + myBooks.Count(HasBookNote);

        var periodDetails = new Dictionary<string, object>
        {
            ["MONTH"] = BuildPeriodBreakdown($"Bu Ay ({TurkishMonths[currentMonth - 1]} {currentYear})", moviesThisMonth, booksThisMonth),
            ["YEAR"] = BuildPeriodBreakdown($"Bu Yıl ({currentYear})", moviesThisYear, booksThisYear),
            ["ALL"] = BuildPeriodBreakdown("Tüm Zamanlar", myMovies, myBooks)
        };
        ViewBag.PeriodDetailsJson = JsonSerializer.Serialize(periodDetails);

        var monthlyMovieCounts = new int[12];
        var monthlyBookCounts = new int[12];
        for (int mIdx = 1; mIdx <= 12; mIdx++)
        {
            monthlyMovieCounts[mIdx - 1] = moviesThisYear.Count(m => m.CreatedAt!.Value.Month == mIdx);
            monthlyBookCounts[mIdx - 1] = booksThisYearParsed.Count(x => x.Created!.Value.Month == mIdx);
        }
        ViewBag.MonthlyMovieCounts = monthlyMovieCounts;
        ViewBag.MonthlyBookCounts = monthlyBookCounts;

        ViewBag.CurrentHeaderTitle = $"{TurkishMonths[currentMonth - 1]} {currentYear}";
        ViewBag.CurrentYear = currentYear;
    }

    // Otium'un çalışma mantığını ve modüllerini tanıtan bilgilendirme sayfasını açar
    [HttpGet]
    public IActionResult About()
    {
        return View();
    }
}