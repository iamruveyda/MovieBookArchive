/*
 * Dosya Adı: Controllers/ReferenceMovieController.cs
 * Açıklama: Yalnızca Yönetici (Admin) ve Editör (Editor) rollerinin ortak film öneri havuzunu
 *           yönetmesini, mükerrer kayıt kontrolüyle yeni film eklemesini ve kullanıcıların kişisel
 *           arşivlerinden yalnızca katalog bilgilerini (ajanda notları gizli) havuza aktarmasını sağlar.
 */

using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MovieBookArchive.Models;
using MovieBookArchive.Services;

namespace MovieBookArchive.Controllers;

[Authorize(Roles = "Admin,Editor")]
public class ReferenceMovieController : Controller
{
    private readonly AppDbContext _context;
    private readonly IFileUploadService _fileUploadService;

    public ReferenceMovieController(AppDbContext context, IFileUploadService fileUploadService)
    {
        _context = context;
        _fileUploadService = fileUploadService;
    }

    // Oturum açan ekip üyesinin veritabanı kimliğini döndürür
    private int? GetCurrentUserId()
    {
        var claimVal = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        return int.TryParse(claimVal, out int userId) ? userId : null;
    }

    // Mükerrer kayıt denetimi için film adını yalnızca harf ve rakamlara indirger
    private static string NormalizeTitle(string title)
    {
        return new string(title.Trim().ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());
    }

    // Ortak film öneri havuzunu ve kullanıcı katkılarından yalnızca katalog bilgilerini (ajanda notları gizli) listeler
    [HttpGet]
    public async Task<IActionResult> Index(
        string? filter,
        string? genre,
        int? year,
        string? posterStatus,
        string? search)
    {
        var userCountry = User.FindFirst("UserCountry")?.Value ?? "Türkiye (TR)";
        var currentUserId = GetCurrentUserId();

        var refQuery = _context.ReferenceMovies.AsQueryable();

        if (filter == "MINE" && currentUserId.HasValue)
            refQuery = refQuery.Where(r => r.CreatedByUserId == currentUserId.Value);
        else if (filter == "ANIMATION")
            refQuery = refQuery.Where(r => r.PageCode == "A");
        else if (filter == "LOCAL")
            refQuery = refQuery.Where(r => r.PageCode != "A" && r.Country != null && r.Country.Contains(userCountry));
        else if (filter == "FOREIGN")
            refQuery = refQuery.Where(r => r.PageCode != "A" && (r.Country == null || !r.Country.Contains(userCountry)));

        if (!string.IsNullOrWhiteSpace(genre))
            refQuery = refQuery.Where(r => r.MovieGenre != null && r.MovieGenre.Contains(genre));

        if (year.HasValue)
            refQuery = refQuery.Where(r => r.ReleaseYear == year.Value);

        if (posterStatus == "MISSING")
            refQuery = refQuery.Where(r => string.IsNullOrEmpty(r.CoverImage));
        else if (posterStatus == "HAS_POSTER")
            refQuery = refQuery.Where(r => !string.IsNullOrEmpty(r.CoverImage));

        if (!string.IsNullOrWhiteSpace(search))
        {
            var q = search.Trim().ToLower();
            refQuery = refQuery.Where(r =>
                r.OriginalTitle.ToLower().Contains(q) ||
                (r.LocalTitle != null && r.LocalTitle.ToLower().Contains(q)) ||
                (r.SeriesName != null && r.SeriesName.ToLower().Contains(q)));
        }

        var refMovies = await refQuery.OrderByDescending(r => r.Id).ToListAsync();

        // Gizlilik Kuralı: Kullanıcıların kişisel ajanda notları ve puanları projekte edilmez, yalnızca künye bilgileri alınır
        var userContributions = await _context.Movies
            .Include(m => m.CreatedByUser)
            .Include(m => m.MediaImages)
            .Where(m => m.CreatedByUserId != null)
            .OrderByDescending(m => m.Id)
            .Select(m => new Movie
            {
                Id = m.Id,
                PageCode = m.PageCode,
                SeriesNo = m.SeriesNo,
                ReleaseYear = m.ReleaseYear,
                OriginalTitle = m.OriginalTitle,
                LocalTitle = m.LocalTitle,
                SeriesName = m.SeriesName,
                ProductionCompany = m.ProductionCompany,
                MovieGenre = m.MovieGenre,
                Country = m.Country,
                ProductionType = m.ProductionType,
                AdaptationType = m.AdaptationType,
                AdaptedBookTitle = m.AdaptedBookTitle,
                AdaptedBookType = m.AdaptedBookType,
                AdaptedBookAuthor = m.AdaptedBookAuthor,
                CoverImage = m.CoverImage,
                CreatedByUser = m.CreatedByUser,
                MediaImages = m.MediaImages
            })
            .ToListAsync();

        ViewBag.UserContributions = userContributions;
        ViewBag.AvailableYears = await _context.ReferenceMovies
            .Where(r => r.ReleaseYear.HasValue)
            .Select(r => r.ReleaseYear!.Value)
            .Distinct()
            .OrderByDescending(y => y)
            .ToListAsync();

        ViewBag.Countries = await _context.Countries.OrderBy(c => c.Name).ToListAsync();
        ViewBag.ExistingSeries = await _context.ReferenceMovies
            .Where(r => r.SeriesName != null && r.SeriesName != "")
            .Select(r => r.SeriesName!)
            .Distinct()
            .OrderBy(s => s)
            .ToListAsync();

        ViewBag.UserCountry = userCountry;
        ViewBag.SelectedFilter = filter;
        ViewBag.SelectedGenre = genre;
        ViewBag.SelectedYear = year;
        ViewBag.SelectedPosterStatus = posterStatus;
        ViewBag.SearchQuery = search;
        return View(refMovies);
    }

    // Ülke seçimine göre arşiv sayfa kodunu (TR: Yerli, Y: Yabancı, A: Animasyon) çözümler
    private static string ResolvePageCode(string? pageCode, List<string>? countries, string userCountry)
    {
        bool isLocal = countries != null && countries.Any(c => c.Contains(userCountry));
        if (pageCode == "LOCAL") return "TR";
        if (string.IsNullOrWhiteSpace(pageCode) || pageCode == "AUTO") return isLocal ? "TR" : "Y";
        return pageCode;
    }

    // Ortak film öneri havuzuna mükerrer kayıt denetimi yaparak yeni film ekler
    [HttpPost]
    public async Task<IActionResult> Create(
        string pageCode,
        int? seriesNo,
        int? releaseYear,
        string originalTitle,
        string? localTitle,
        string? seriesName,
        string? productionCompany,
        List<string>? movieGenres,
        List<string>? countries,
        string? productionType,
        string? adaptationType,
        string? adaptedBookTitle,
        string? adaptedBookType,
        string? adaptedBookAuthor,
        List<IFormFile>? coverFiles)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(originalTitle))
                return Json(new { success = false, message = "Orijinal film adı zorunludur." });

            string normalizedTitle = NormalizeTitle(originalTitle);
            var existingRefs = await _context.ReferenceMovies
                .Where(r => r.ReleaseYear == releaseYear)
                .Select(r => r.OriginalTitle)
                .ToListAsync();

            if (existingRefs.Any(t => NormalizeTitle(t) == normalizedTitle))
                return Json(new { success = false, message = $"'{originalTitle.Trim()}' ({releaseYear}) öneri havuzunda zaten mevcut." });

            var userCountry = User.FindFirst("UserCountry")?.Value ?? "Türkiye (TR)";
            var resolvedCode = ResolvePageCode(pageCode, countries, userCountry);
            var encodedImages = await _fileUploadService.SaveMultipleImagesAsync(coverFiles, null, "movie");

            var refMovie = new ReferenceMovie
            {
                PageCode = resolvedCode,
                SeriesNo = seriesNo,
                ReleaseYear = releaseYear,
                OriginalTitle = originalTitle.Trim(),
                LocalTitle = string.IsNullOrWhiteSpace(localTitle) ? null : localTitle.Trim(),
                SeriesName = string.IsNullOrWhiteSpace(seriesName) ? null : seriesName.Trim(),
                ProductionCompany = string.IsNullOrWhiteSpace(productionCompany) ? null : productionCompany.Trim(),
                MovieGenre = movieGenres != null && movieGenres.Any() ? string.Join(", ", movieGenres.Distinct()) : null,
                Country = countries != null && countries.Any() ? string.Join(", ", countries.Distinct()) : null,
                ProductionType = string.IsNullOrWhiteSpace(productionType) ? null : productionType,
                AdaptationType = string.IsNullOrWhiteSpace(adaptationType) || adaptationType == "O" ? null : adaptationType,
                AdaptedBookTitle = string.IsNullOrWhiteSpace(adaptedBookTitle) ? null : adaptedBookTitle.Trim(),
                AdaptedBookType = string.IsNullOrWhiteSpace(adaptedBookType) ? null : adaptedBookType,
                AdaptedBookAuthor = string.IsNullOrWhiteSpace(adaptedBookAuthor) ? null : adaptedBookAuthor.Trim(),
                CoverImage = encodedImages.FirstOrDefault(),
                CreatedByUserId = GetCurrentUserId()
            };

            _context.ReferenceMovies.Add(refMovie);
            await _context.SaveChangesAsync();
            return Json(new { success = true, message = "Film ortak öneri havuzuna eklendi." });
        }
        catch (Exception ex)
        {
            var detail = ex.InnerException?.Message ?? ex.Message;
            return Json(new { success = false, message = $"Kayıt hatası: {detail}" });
        }
    }

    // Ortak öneri havuzundaki bir filmi günceller (kullanıcıların kendi arşiv kayıtlarını etkilemez)
    [HttpPost]
    public async Task<IActionResult> Edit(
        int id,
        string pageCode,
        int? seriesNo,
        int? releaseYear,
        string originalTitle,
        string? localTitle,
        string? seriesName,
        string? productionCompany,
        List<string>? movieGenres,
        List<string>? countries,
        string? productionType,
        string? adaptationType,
        string? adaptedBookTitle,
        string? adaptedBookType,
        string? adaptedBookAuthor,
        List<IFormFile>? coverFiles)
    {
        try
        {
            var refMovie = await _context.ReferenceMovies.FindAsync(id);
            if (refMovie == null)
                return Json(new { success = false, message = "Öneri havuzu kaydı bulunamadı." });

            var userCountry = User.FindFirst("UserCountry")?.Value ?? "Türkiye (TR)";
            var resolvedCode = ResolvePageCode(pageCode, countries, userCountry);
            var newImages = await _fileUploadService.SaveMultipleImagesAsync(coverFiles, null, "movie");

            if (newImages.Any())
                refMovie.CoverImage = newImages.First();

            refMovie.PageCode = resolvedCode;
            refMovie.SeriesNo = seriesNo;
            refMovie.ReleaseYear = releaseYear;
            refMovie.OriginalTitle = originalTitle.Trim();
            refMovie.LocalTitle = string.IsNullOrWhiteSpace(localTitle) ? null : localTitle.Trim();
            refMovie.SeriesName = string.IsNullOrWhiteSpace(seriesName) ? null : seriesName.Trim();
            refMovie.ProductionCompany = string.IsNullOrWhiteSpace(productionCompany) ? null : productionCompany.Trim();
            refMovie.MovieGenre = movieGenres != null && movieGenres.Any() ? string.Join(", ", movieGenres.Distinct()) : null;
            refMovie.Country = countries != null && countries.Any() ? string.Join(", ", countries.Distinct()) : null;
            refMovie.ProductionType = string.IsNullOrWhiteSpace(productionType) ? null : productionType;
            refMovie.AdaptationType = string.IsNullOrWhiteSpace(adaptationType) || adaptationType == "O" ? null : adaptationType;
            refMovie.AdaptedBookTitle = string.IsNullOrWhiteSpace(adaptedBookTitle) ? null : adaptedBookTitle.Trim();
            refMovie.AdaptedBookType = string.IsNullOrWhiteSpace(adaptedBookType) ? null : adaptedBookType;
            refMovie.AdaptedBookAuthor = string.IsNullOrWhiteSpace(adaptedBookAuthor) ? null : adaptedBookAuthor.Trim();

            await _context.SaveChangesAsync();
            return Json(new { success = true, message = "Öneri havuzu film bilgileri güncellendi." });
        }
        catch (Exception ex)
        {
            var detail = ex.InnerException?.Message ?? ex.Message;
            return Json(new { success = false, message = $"Güncelleme hatası: {detail}" });
        }
    }

    // Kullanıcının eklediği bir filmi bağımsız bir kopya olarak ortak öneri havuzuna aktarır
    [HttpPost]
    public async Task<IActionResult> ImportFromUserMovie(int userMovieId)
    {
        var userMovie = await _context.Movies
            .Include(m => m.MediaImages)
            .FirstOrDefaultAsync(m => m.Id == userMovieId);

        if (userMovie == null)
            return Json(new { success = false, message = "Kaynak film kaydı bulunamadı." });

        string normalizedTitle = NormalizeTitle(userMovie.OriginalTitle);
        var existingRefs = await _context.ReferenceMovies
            .Where(r => r.ReleaseYear == userMovie.ReleaseYear)
            .Select(r => r.OriginalTitle)
            .ToListAsync();

        if (existingRefs.Any(t => NormalizeTitle(t) == normalizedTitle))
            return Json(new { success = false, message = "Bu film zaten öneri havuzunda mevcut." });

        var selectedPoster = userMovie.MediaImages
            .OrderByDescending(i => i.IsPrimary)
            .FirstOrDefault()?.ImagePath ?? userMovie.CoverImage;

        _context.ReferenceMovies.Add(new ReferenceMovie
        {
            PageCode = userMovie.PageCode,
            SeriesNo = userMovie.SeriesNo,
            ReleaseYear = userMovie.ReleaseYear,
            OriginalTitle = userMovie.OriginalTitle,
            LocalTitle = userMovie.LocalTitle,
            SeriesName = userMovie.SeriesName,
            ProductionCompany = userMovie.ProductionCompany,
            MovieGenre = userMovie.MovieGenre,
            Country = userMovie.Country,
            ProductionType = userMovie.ProductionType,
            AdaptationType = userMovie.AdaptationType,
            AdaptedBookTitle = userMovie.AdaptedBookTitle,
            AdaptedBookType = userMovie.AdaptedBookType,
            AdaptedBookAuthor = userMovie.AdaptedBookAuthor,
            CoverImage = selectedPoster,
            CreatedByUserId = GetCurrentUserId()
        });

        await _context.SaveChangesAsync();
        return Json(new { success = true, message = $"'{userMovie.OriginalTitle}' öneri havuzuna bağımsız kopya olarak aktarıldı." });
    }

    // Kullanıcının yüklediği afişi mevcut öneri havuzu film kaydına kopyalar
    [HttpPost]
    public async Task<IActionResult> CopyPosterToReference(int userMovieId, int referenceMovieId)
    {
        var userMovie = await _context.Movies.Include(m => m.MediaImages).FirstOrDefaultAsync(m => m.Id == userMovieId);
        var refMovie = await _context.ReferenceMovies.FindAsync(referenceMovieId);

        if (userMovie == null || refMovie == null)
            return Json(new { success = false, message = "Film veya öneri havuzu kaydı bulunamadı." });

        var poster = userMovie.MediaImages.OrderByDescending(i => i.IsPrimary).FirstOrDefault()?.ImagePath ?? userMovie.CoverImage;
        if (string.IsNullOrEmpty(poster))
            return Json(new { success = false, message = "Kullanıcı kaydında kopyalanacak afiş bulunmuyor." });

        refMovie.CoverImage = poster;
        await _context.SaveChangesAsync();
        return Json(new { success = true, message = $"'{refMovie.OriginalTitle}' için kullanıcı afişi öneri havuzuna kopyalandı." });
    }

    // Öneri havuzundaki filmin afiş görselini kaldırır
    [HttpPost]
    public async Task<IActionResult> DeletePoster(int id)
    {
        var refMovie = await _context.ReferenceMovies.FindAsync(id);
        if (refMovie == null) return Json(new { success = false, message = "Kayıt bulunamadı." });

        refMovie.CoverImage = null;
        await _context.SaveChangesAsync();
        return Json(new { success = true, message = "Afiş kaldırıldı." });
    }

    // Ortak öneri havuzundan film kaydını siler
    [HttpPost]
    public async Task<IActionResult> Delete(int id)
    {
        var refMovie = await _context.ReferenceMovies.FindAsync(id);
        if (refMovie == null) return Json(new { success = false, message = "Öneri havuzu kaydı bulunamadı." });

        _context.ReferenceMovies.Remove(refMovie);
        await _context.SaveChangesAsync();
        return Json(new { success = true, message = "Film öneri havuzundan kaldırıldı." });
    }
}