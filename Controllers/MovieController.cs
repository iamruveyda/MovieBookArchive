/*
 * Dosya Adı: Controllers/MovieController.cs
 * Açıklama: Oturum açan her kullanıcının yalnızca kendi kişisel film arşivini
 *           görüntülemesini, gelişmiş filtre ve iki kademeli sıralama ile aramasını,
 *           yeni film eklemesini, çoklu afiş galerisi ve detaylı film ajandasını yönetmesini sağlar.
 */

using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MovieBookArchive.Helpers;
using MovieBookArchive.Models;
using MovieBookArchive.Services;

namespace MovieBookArchive.Controllers;

[Authorize]
public class MovieController : Controller
{
    private readonly AppDbContext _context;
    private readonly IFileUploadService _fileUploadService;

    public MovieController(AppDbContext context, IFileUploadService fileUploadService)
    {
        _context = context;
        _fileUploadService = fileUploadService;
    }

    // Aktif oturum çerezinden kullanıcının veritabanı ID'sini okur
    private int? GetCurrentUserId()
    {
        var claimVal = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        return int.TryParse(claimVal, out int userId) ? userId : null;
    }

    // Birincil sıralama ölçütünü LINQ sorgusuna uygular
    private static IOrderedQueryable<Movie> ApplyPrimarySort(IQueryable<Movie> query, string sortKey)
    {
        return sortKey switch
        {
            "CREATED_ASC" => query.OrderBy(m => m.CreatedAt).ThenBy(m => m.Id),
            "TITLE_ASC" => query.OrderBy(m => m.OriginalTitle),
            "TITLE_DESC" => query.OrderByDescending(m => m.OriginalTitle),
            "LOCAL_ASC" => query.OrderBy(m => m.LocalTitle ?? m.OriginalTitle),
            "LOCAL_DESC" => query.OrderByDescending(m => m.LocalTitle ?? m.OriginalTitle),
            "YEAR_DESC" => query.OrderByDescending(m => m.ReleaseYear ?? 0),
            "YEAR_ASC" => query.OrderBy(m => m.ReleaseYear ?? int.MaxValue),
            "RATING_DESC" => query.OrderByDescending(m => m.OverallRating ?? -1),
            "RATING_ASC" => query.OrderBy(m => m.OverallRating ?? double.MaxValue),
            _ => query.OrderByDescending(m => m.CreatedAt).ThenByDescending(m => m.Id)
        };
    }

    // Birincil sıralamada eşitlik durumunda devreye giren ikincil sıralamayı (ThenBy) uygular
    private static IOrderedQueryable<Movie> ApplySecondarySort(IOrderedQueryable<Movie> query, string? sortKey)
    {
        if (string.IsNullOrWhiteSpace(sortKey)) return query.ThenByDescending(m => m.Id);

        return sortKey switch
        {
            "CREATED_DESC" => query.ThenByDescending(m => m.CreatedAt).ThenByDescending(m => m.Id),
            "CREATED_ASC" => query.ThenBy(m => m.CreatedAt).ThenBy(m => m.Id),
            "TITLE_ASC" => query.ThenBy(m => m.OriginalTitle),
            "TITLE_DESC" => query.ThenByDescending(m => m.OriginalTitle),
            "LOCAL_ASC" => query.ThenBy(m => m.LocalTitle ?? m.OriginalTitle),
            "LOCAL_DESC" => query.ThenByDescending(m => m.LocalTitle ?? m.OriginalTitle),
            "YEAR_DESC" => query.ThenByDescending(m => m.ReleaseYear ?? 0),
            "YEAR_ASC" => query.ThenBy(m => m.ReleaseYear ?? int.MaxValue),
            "RATING_DESC" => query.ThenByDescending(m => m.OverallRating ?? -1),
            "RATING_ASC" => query.ThenBy(m => m.OverallRating ?? double.MaxValue),
            _ => query.ThenByDescending(m => m.Id)
        };
    }

    // Kişisel film kataloğunu kategori sekmeleri, çoklu filtreler, kapsamlı arama ve çift sıralama ile listeler
    [HttpGet]
    public async Task<IActionResult> Index(
        string? filter,
        string? genre,
        string? country,
        int? categoryId,
        string? watchedPlace,
        int? yearFrom,
        int? yearTo,
        string? addedFrom,
        string? addedTo,
        string? watchedFrom,
        string? watchedTo,
        string? posterStatus,
        string? personalTag,
        string? searchType,
        string? search,
        string? sortOrder,
        string? sortOrder2,
        string? viewMode)
    {
        var userCountry = User.FindFirst("UserCountry")?.Value ?? "Türkiye (TR)";
        var currentUserId = GetCurrentUserId();

        // Veri izolasyonu: Her kullanıcı yalnızca kendi eklediği filmleri sorgulayabilir
        var query = _context.Movies
            .Include(m => m.Category)
            .Include(m => m.MediaImages)
            .Where(m => currentUserId.HasValue && m.CreatedByUserId == currentUserId.Value);

        // Üst sekme kapsamı: Animasyon, Yerli (kullanıcı ülkesi) veya Yabancı yapımlar
        if (filter == "ANIMATION")
        {
            query = query.Where(m => m.PageCode == "A");
        }
        else if (filter == "LOCAL")
        {
            query = query.Where(m => m.PageCode != "A" && m.Country != null && m.Country.Contains(userCountry));
        }
        else if (filter == "FOREIGN")
        {
            query = query.Where(m => m.PageCode != "A" && (m.Country == null || !m.Country.Contains(userCountry)));
        }

        if (categoryId.HasValue)
            query = query.Where(m => m.CategoryId == categoryId.Value);

        if (!string.IsNullOrWhiteSpace(watchedPlace))
        {
            var wp = watchedPlace.Trim();
            query = query.Where(m => m.WatchedPlace != null && m.WatchedPlace.StartsWith(wp));
        }

        if (!string.IsNullOrWhiteSpace(genre))
            query = query.Where(m => m.MovieGenre != null && m.MovieGenre.Contains(genre));

        if (!string.IsNullOrWhiteSpace(country))
            query = query.Where(m => m.Country != null && m.Country.Contains(country));

        if (yearFrom.HasValue)
            query = query.Where(m => m.ReleaseYear >= yearFrom.Value);

        if (yearTo.HasValue)
            query = query.Where(m => m.ReleaseYear <= yearTo.Value);

        var parsedAddedFrom = ArchiveHelper.ParseTurkishFilterDate(addedFrom);
        if (parsedAddedFrom.HasValue)
            query = query.Where(m => m.CreatedAt >= parsedAddedFrom.Value);

        var parsedAddedTo = ArchiveHelper.ParseTurkishFilterDate(addedTo);
        if (parsedAddedTo.HasValue)
        {
            var endDate = parsedAddedTo.Value.AddDays(1).AddTicks(-1);
            query = query.Where(m => m.CreatedAt <= endDate);
        }

        if (posterStatus == "MISSING")
            query = query.Where(m => string.IsNullOrEmpty(m.CoverImage) && !m.MediaImages.Any());
        else if (posterStatus == "HAS_POSTER")
            query = query.Where(m => !string.IsNullOrEmpty(m.CoverImage) || m.MediaImages.Any());

        if (!string.IsNullOrWhiteSpace(personalTag))
        {
            var tagQ = personalTag.Trim().ToLower();
            query = query.Where(m =>
                (m.PersonalTags != null && m.PersonalTags.ToLower().Contains(tagQ)) ||
                (m.MoodTags != null && m.MoodTags.ToLower().Contains(tagQ)));
        }

        // Seçilen arama kapsamına (Film Adı, Seri Adı veya Etiketler) göre filtreleme
        var activeSearchType = string.IsNullOrWhiteSpace(searchType) ? "GENERAL" : searchType;
        if (!string.IsNullOrWhiteSpace(search))
        {
            var q = search.Trim().ToLower();
            if (activeSearchType == "SERIES")
            {
                query = query.Where(m => m.SeriesName != null && m.SeriesName.ToLower().Contains(q));
            }
            else if (activeSearchType == "TAG")
            {
                query = query.Where(m =>
                    (m.PersonalTags != null && m.PersonalTags.ToLower().Contains(q)) ||
                    (m.MoodTags != null && m.MoodTags.ToLower().Contains(q)));
            }
            else
            {
                query = query.Where(m =>
                    m.OriginalTitle.ToLower().Contains(q) ||
                    (m.LocalTitle != null && m.LocalTitle.ToLower().Contains(q)));
            }
        }

        var primarySort = string.IsNullOrWhiteSpace(sortOrder) ? "CREATED_DESC" : sortOrder;
        var orderedQuery = ApplyPrimarySort(query, primarySort);
        orderedQuery = ApplySecondarySort(orderedQuery, sortOrder2);

        var movies = await orderedQuery.ToListAsync();

        // Metin olarak saklanan esnek izlenme tarihlerini bellek üzerinde aralık kontrolünden geçirir
        var parsedWatchedFrom = ArchiveHelper.ParseTurkishFilterDate(watchedFrom);
        var parsedWatchedTo = ArchiveHelper.ParseTurkishFilterDate(watchedTo);
        if (parsedWatchedFrom.HasValue || parsedWatchedTo.HasValue)
        {
            movies = movies.Where(m =>
            {
                var range = ArchiveHelper.ParseFlexibleDateRange(m.WatchedDate);
                if (!range.HasValue) return false;
                if (parsedWatchedFrom.HasValue && range.Value.End < parsedWatchedFrom.Value) return false;
                if (parsedWatchedTo.HasValue && range.Value.Start > parsedWatchedTo.Value) return false;
                return true;
            }).ToList();
        }

        ViewBag.Categories = await _context.Categories
            .Where(c => c.MediaType == "MOVIE" && c.UserId == currentUserId)
            .OrderBy(c => c.Name)
            .ToListAsync();

        ViewBag.Countries = await _context.Countries.OrderBy(c => c.Name).ToListAsync();
        ViewBag.ExistingSeries = await _context.Movies
            .Where(m => currentUserId.HasValue && m.CreatedByUserId == currentUserId.Value && m.SeriesName != null && m.SeriesName != "")
            .Select(m => m.SeriesName!)
            .Distinct()
            .OrderBy(s => s)
            .ToListAsync();

        ViewBag.UserCountry = userCountry;
        ViewBag.SelectedFilter = filter;
        ViewBag.SelectedCategoryId = categoryId;
        ViewBag.SelectedWatchedPlace = watchedPlace;
        ViewBag.SelectedGenre = genre;
        ViewBag.SelectedCountry = country;
        ViewBag.YearFrom = yearFrom ?? 1888;
        ViewBag.YearTo = yearTo ?? 2050;
        ViewBag.HasYearFilter = yearFrom.HasValue || yearTo.HasValue;
        ViewBag.AddedFrom = parsedAddedFrom?.ToString("dd.MM.yyyy");
        ViewBag.AddedTo = parsedAddedTo?.ToString("dd.MM.yyyy");
        ViewBag.WatchedFrom = parsedWatchedFrom?.ToString("dd.MM.yyyy");
        ViewBag.WatchedTo = parsedWatchedTo?.ToString("dd.MM.yyyy");
        ViewBag.SelectedPosterStatus = posterStatus;
        ViewBag.PersonalTag = personalTag;
        ViewBag.SearchType = activeSearchType;
        ViewBag.SearchQuery = search;
        ViewBag.SortOrder = primarySort;
        ViewBag.SortOrder2 = sortOrder2 ?? "";
        ViewBag.ViewMode = string.IsNullOrWhiteSpace(viewMode) ? "GRID" : viewMode;
        return View(movies);
    }

    // Yeni film ekleme formunda ortak film öneri havuzundan (EF Core ile) otomatik tamamlama önerileri döndürür
    [HttpGet]
    public async Task<IActionResult> SearchSuggestions(string q)
    {
        if (string.IsNullOrWhiteSpace(q) || q.Trim().Length < 2)
            return Json(new List<object>());

        var term = q.Trim().ToLower();
        var items = await _context.ReferenceMovies
            .Where(r => r.OriginalTitle.ToLower().Contains(term) ||
                        (r.LocalTitle != null && r.LocalTitle.ToLower().Contains(term)))
            .Take(6)
            .Select(r => new
            {
                id = r.Id,
                pageCode = r.PageCode ?? "Y",
                seriesNo = r.SeriesNo,
                releaseYear = r.ReleaseYear,
                originalTitle = r.OriginalTitle,
                localTitle = r.LocalTitle ?? "",
                seriesName = r.SeriesName ?? "",
                productionCompany = r.ProductionCompany ?? "",
                movieGenre = r.MovieGenre ?? "",
                country = r.Country ?? "",
                productionType = r.ProductionType ?? "",
                adaptationType = r.AdaptationType ?? "O",
                adaptedBookTitle = r.AdaptedBookTitle ?? "",
                adaptedBookType = r.AdaptedBookType ?? "",
                adaptedBookAuthor = r.AdaptedBookAuthor ?? ""
            })
            .ToListAsync();

        return Json(items);
    }

    // Mevcut bir kişisel koleksiyonun yetkisini doğrular veya girilen isimle yeni koleksiyon oluşturur
    private async Task<int?> ResolveCollectionIdAsync(int? selectedCategoryId, string? newCollectionName, int? userId)
    {
        if (!string.IsNullOrWhiteSpace(newCollectionName) && userId.HasValue)
        {
            var trimmed = newCollectionName.Trim();
            var existing = await _context.Categories
                .FirstOrDefaultAsync(c => c.UserId == userId.Value && c.MediaType == "MOVIE" && c.Name.ToLower() == trimmed.ToLower());

            if (existing != null) return existing.Id;

            var newCategory = new Category
            {
                UserId = userId.Value,
                Name = trimmed,
                MediaType = "MOVIE"
            };
            _context.Categories.Add(newCategory);
            await _context.SaveChangesAsync();
            return newCategory.Id;
        }

        if (selectedCategoryId.HasValue && selectedCategoryId.Value > 0 && userId.HasValue)
        {
            bool ownsCategory = await _context.Categories.AnyAsync(c => c.Id == selectedCategoryId.Value && c.UserId == userId.Value);
            return ownsCategory ? selectedCategoryId.Value : null;
        }

        return null;
    }

    // Kullanıcının ülke bilgisine göre yapımın sayfa kodunu (TR: Yerli, Y: Yabancı, A: Animasyon) belirler
    private static string ResolvePageCode(string? pageCode, List<string>? countries, string userCountry)
    {
        bool isLocal = countries != null && countries.Any(c => c.Contains(userCountry));
        if (pageCode == "LOCAL") return "TR";
        if (string.IsNullOrWhiteSpace(pageCode) || pageCode == "AUTO") return isLocal ? "TR" : "Y";
        return pageCode;
    }

    // Kullanıcının kişisel arşivine yeni film ve çoklu afiş galerisi kaydeder (Kapak yüklenmemişse havuzdan tamamlar)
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
        int? categoryId,
        string? newCollectionName,
        List<IFormFile>? coverFiles)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(originalTitle))
            {
                return Json(new { success = false, message = "Orijinal film adı zorunludur." });
            }

            var userCountry = User.FindFirst("UserCountry")?.Value ?? "Türkiye (TR)";
            var resolvedCode = ResolvePageCode(pageCode, countries, userCountry);
            var encodedImages = await _fileUploadService.SaveMultipleImagesAsync(coverFiles, null, "movie");
            var currentUserId = GetCurrentUserId();
            var resolvedCategoryId = await ResolveCollectionIdAsync(categoryId, newCollectionName, currentUserId);

            var movie = new Movie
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
                CategoryId = resolvedCategoryId,
                CoverImage = encodedImages.FirstOrDefault(),
                CreatedByUserId = currentUserId,
                CreatedAt = DateTime.Now
            };

            // Kullanıcı afiş yüklemediyse ortak öneri havuzundaki eşleşen yapımın afişini otomatik aktarır
            if (string.IsNullOrEmpty(movie.CoverImage))
            {
                var matchedRef = await _context.ReferenceMovies
                    .FirstOrDefaultAsync(r => r.OriginalTitle.ToLower() == movie.OriginalTitle.ToLower() && r.CoverImage != null);
                if (matchedRef != null)
                {
                    movie.CoverImage = matchedRef.CoverImage;
                    encodedImages.Add(matchedRef.CoverImage!);
                }
            }

            _context.Movies.Add(movie);
            await _context.SaveChangesAsync();

            for (int i = 0; i < encodedImages.Count; i++)
            {
                _context.MediaImages.Add(new MediaImage
                {
                    MediaType = "MOVIE",
                    MovieId = movie.Id,
                    ImagePath = encodedImages[i],
                    IsPrimary = i == 0 ? 1 : 0
                });
            }
            await _context.SaveChangesAsync();

            return Json(new { success = true, message = "Film kişisel arşivinize kaydedildi." });
        }
        catch (Exception ex)
        {
            var detail = ex.InnerException?.Message ?? ex.Message;
            return Json(new { success = false, message = $"Kayıt hatası: {detail}" });
        }
    }

    // Yalnızca film sahibinin künye bilgilerini güncellemesini ve galeriye yeni afiş eklemesini sağlar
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
        int? categoryId,
        string? newCollectionName,
        List<IFormFile>? coverFiles)
    {
        try
        {
            var movie = await _context.Movies
                .Include(m => m.MediaImages)
                .FirstOrDefaultAsync(m => m.Id == id);

            if (movie == null)
                return Json(new { success = false, message = "Güncellenecek film bulunamadı." });

            var currentUserId = GetCurrentUserId();
            if (movie.CreatedByUserId != currentUserId)
                return Json(new { success = false, message = "Yalnızca kendi kişisel filmlerinizi düzenleyebilirsiniz." });

            var userCountry = User.FindFirst("UserCountry")?.Value ?? "Türkiye (TR)";
            var resolvedCode = ResolvePageCode(pageCode, countries, userCountry);
            var newImages = await _fileUploadService.SaveMultipleImagesAsync(coverFiles, null, "movie");

            if (newImages.Any())
            {
                bool hasPrimary = movie.MediaImages.Any(img => img.IsPrimary == 1);
                for (int i = 0; i < newImages.Count; i++)
                {
                    bool makePrimary = !hasPrimary && i == 0;
                    _context.MediaImages.Add(new MediaImage
                    {
                        MediaType = "MOVIE",
                        MovieId = movie.Id,
                        ImagePath = newImages[i],
                        IsPrimary = makePrimary ? 1 : 0
                    });
                    if (makePrimary) movie.CoverImage = newImages[i];
                }
            }

            movie.PageCode = resolvedCode;
            movie.SeriesNo = seriesNo;
            movie.ReleaseYear = releaseYear;
            movie.OriginalTitle = originalTitle.Trim();
            movie.LocalTitle = string.IsNullOrWhiteSpace(localTitle) ? null : localTitle.Trim();
            movie.SeriesName = string.IsNullOrWhiteSpace(seriesName) ? null : seriesName.Trim();
            movie.ProductionCompany = string.IsNullOrWhiteSpace(productionCompany) ? null : productionCompany.Trim();
            movie.MovieGenre = movieGenres != null && movieGenres.Any() ? string.Join(", ", movieGenres.Distinct()) : null;
            movie.Country = countries != null && countries.Any() ? string.Join(", ", countries.Distinct()) : null;
            movie.ProductionType = string.IsNullOrWhiteSpace(productionType) ? null : productionType;
            movie.AdaptationType = string.IsNullOrWhiteSpace(adaptationType) || adaptationType == "O" ? null : adaptationType;
            movie.AdaptedBookTitle = string.IsNullOrWhiteSpace(adaptedBookTitle) ? null : adaptedBookTitle.Trim();
            movie.AdaptedBookType = string.IsNullOrWhiteSpace(adaptedBookType) ? null : adaptedBookType;
            movie.AdaptedBookAuthor = string.IsNullOrWhiteSpace(adaptedBookAuthor) ? null : adaptedBookAuthor.Trim();
            movie.CategoryId = await ResolveCollectionIdAsync(categoryId, newCollectionName, currentUserId);

            await _context.SaveChangesAsync();
            return Json(new { success = true, message = "Film bilgileri güncellendi." });
        }
        catch (Exception ex)
        {
            var detail = ex.InnerException?.Message ?? ex.Message;
            return Json(new { success = false, message = $"Güncelleme hatası: {detail}" });
        }
    }

    // Çoklu afiş galerisindeki seçilen görseli filmin ana kapağı olarak sabitler
    [HttpPost]
    public async Task<IActionResult> SetPrimaryPoster(int movieId, int imageId)
    {
        var movie = await _context.Movies.Include(m => m.MediaImages).FirstOrDefaultAsync(m => m.Id == movieId);
        if (movie == null) return Json(new { success = false, message = "Film bulunamadı." });

        var currentUserId = GetCurrentUserId();
        if (movie.CreatedByUserId != currentUserId)
            return Json(new { success = false, message = "Yalnızca kendi eklediğiniz filmlerin kapağını değiştirebilirsiniz." });

        foreach (var img in movie.MediaImages)
        {
            img.IsPrimary = img.Id == imageId ? 1 : 0;
            if (img.Id == imageId) movie.CoverImage = img.ImagePath;
        }

        await _context.SaveChangesAsync();
        return Json(new { success = true, message = "Ana film afişi sabitlendi." });
    }

    // Galeriden görsel siler; silinen görsel ana kapaksa sıradaki görseli otomatik kapak yapar
    [HttpPost]
    public async Task<IActionResult> DeletePoster(int movieId, int imageId)
    {
        var movie = await _context.Movies.Include(m => m.MediaImages).FirstOrDefaultAsync(m => m.Id == movieId);
        if (movie == null) return Json(new { success = false, message = "Film bulunamadı." });

        var currentUserId = GetCurrentUserId();
        if (movie.CreatedByUserId != currentUserId)
            return Json(new { success = false, message = "Yalnızca kendi eklediğiniz filmlerin afişlerini silebilirsiniz." });

        var img = movie.MediaImages.FirstOrDefault(i => i.Id == imageId);
        if (img == null) return Json(new { success = false, message = "Afiş bulunamadı." });

        bool wasPrimary = img.IsPrimary == 1;
        _context.MediaImages.Remove(img);
        await _context.SaveChangesAsync();

        var remaining = movie.MediaImages.Where(i => i.Id != imageId).OrderBy(i => i.Id).ToList();
        if (wasPrimary)
        {
            var nextPrimary = remaining.FirstOrDefault();
            if (nextPrimary != null)
            {
                nextPrimary.IsPrimary = 1;
                movie.CoverImage = nextPrimary.ImagePath;
            }
            else
            {
                movie.CoverImage = null;
            }
            await _context.SaveChangesAsync();
        }

        return Json(new { success = true, message = "Afiş galeriden kaldırıldı." });
    }

    // Filmi ve galerisindeki tüm görselleri kullanıcının arşivinden kalıcı olarak siler
    [HttpPost]
    public async Task<IActionResult> Delete(int id)
    {
        var movie = await _context.Movies
            .Include(m => m.MediaImages)
            .FirstOrDefaultAsync(m => m.Id == id);

        if (movie == null) return Json(new { success = false, message = "Film bulunamadı." });

        var currentUserId = GetCurrentUserId();
        if (movie.CreatedByUserId != currentUserId)
            return Json(new { success = false, message = "Yalnızca kendi eklediğiniz filmleri silebilirsiniz." });

        _context.MediaImages.RemoveRange(movie.MediaImages);
        _context.Movies.Remove(movie);
        await _context.SaveChangesAsync();
        return Json(new { success = true, message = "Film kişisel arşivinizden silindi." });
    }

    // Film ajandası detay sayfasını açar ve kullanıcının kendi arşivindeki kayıt sıra numarasını hesaplar
    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var currentUserId = GetCurrentUserId();
        var movie = await _context.Movies
            .Include(m => m.Category)
            .Include(m => m.MediaImages)
            .FirstOrDefaultAsync(m => m.Id == id);

        if (movie == null) return NotFound();
        if (movie.CreatedByUserId != currentUserId) return RedirectToAction("AccessDenied", "Auth");

        var userMovieIds = await _context.Movies
            .Where(m => m.CreatedByUserId == movie.CreatedByUserId)
            .OrderBy(m => m.Id)
            .Select(m => m.Id)
            .ToListAsync();

        int entryNumber = userMovieIds.IndexOf(movie.Id) + 1;
        ViewBag.EntryNumber = entryNumber > 0 ? entryNumber : movie.Id;
        return View(movie);
    }

    // İzleme notlarını, replikleri ve 8 kriterli puanlamayı (ortalamasını hesaplayarak) kaydeder
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveJournal(
        int id,
        string? watchDay,
        string? watchMonth,
        string? watchYear,
        string? watchedPlaceType,
        string? watchedPlaceNote,
        string? locationAddress,
        string? watchedWith,
        string? recommendTo,
        List<string>? moodTags,
        string? personalTags,
        string? favoriteCharacter,
        string? memorableQuote,
        string? shortSummary,
        string? personalReview,
        string? scoreStory,
        string? scoreActing,
        string? scoreDirecting,
        string? scoreCinematography,
        string? scoreMusic,
        string? scoreEditing,
        string? scoreDialogue,
        string? scoreEmotion)
    {
        var currentUserId = GetCurrentUserId();
        var movie = await _context.Movies.FirstOrDefaultAsync(m => m.Id == id);

        if (movie == null) return NotFound();
        if (movie.CreatedByUserId != currentUserId) return RedirectToAction("AccessDenied", "Auth");

        var dateParts = new List<string>();
        if (!string.IsNullOrWhiteSpace(watchDay) && !string.IsNullOrWhiteSpace(watchMonth))
            dateParts.Add(watchDay.Trim());
        if (!string.IsNullOrWhiteSpace(watchMonth))
            dateParts.Add(watchMonth.Trim());
        if (!string.IsNullOrWhiteSpace(watchYear))
            dateParts.Add(watchYear.Trim());
        movie.WatchedDate = dateParts.Any() ? string.Join(" ", dateParts) : null;

        var placeType = watchedPlaceType?.Trim() ?? string.Empty;
        var placeNote = watchedPlaceNote?.Trim() ?? string.Empty;
        if (!string.IsNullOrEmpty(placeType) && !string.IsNullOrEmpty(placeNote))
            movie.WatchedPlace = $"{placeType} — {placeNote}";
        else if (!string.IsNullOrEmpty(placeType))
            movie.WatchedPlace = placeType;
        else if (!string.IsNullOrEmpty(placeNote))
            movie.WatchedPlace = placeNote;
        else
            movie.WatchedPlace = null;

        movie.LocationAddress = string.IsNullOrWhiteSpace(locationAddress) ? null : locationAddress.Trim();
        movie.WatchedWith = string.IsNullOrWhiteSpace(watchedWith) ? null : watchedWith.Trim();
        movie.RecommendTo = string.IsNullOrWhiteSpace(recommendTo) ? null : recommendTo.Trim();
        movie.MoodTags = moodTags != null && moodTags.Any() ? string.Join(", ", moodTags.Distinct()) : null;
        movie.PersonalTags = string.IsNullOrWhiteSpace(personalTags) ? null : personalTags.Trim();
        movie.FavoriteCharacter = string.IsNullOrWhiteSpace(favoriteCharacter) ? null : favoriteCharacter.Trim();
        movie.MemorableQuote = string.IsNullOrWhiteSpace(memorableQuote) ? null : memorableQuote.Trim();
        movie.ShortSummary = string.IsNullOrWhiteSpace(shortSummary) ? null : shortSummary.Trim();
        movie.PersonalReview = string.IsNullOrWhiteSpace(personalReview) ? null : personalReview.Trim();

        // 8 değerlendirme ölçütü yarımşar puan hassasiyetinde ayrıştırılır
        movie.ScoreStory = ArchiveHelper.ParseCriteriaScore(scoreStory);
        movie.ScoreActing = ArchiveHelper.ParseCriteriaScore(scoreActing);
        movie.ScoreDirecting = ArchiveHelper.ParseCriteriaScore(scoreDirecting);
        movie.ScoreCinematography = ArchiveHelper.ParseCriteriaScore(scoreCinematography);
        movie.ScoreMusic = ArchiveHelper.ParseCriteriaScore(scoreMusic);
        movie.ScoreEditing = ArchiveHelper.ParseCriteriaScore(scoreEditing);
        movie.ScoreDialogue = ArchiveHelper.ParseCriteriaScore(scoreDialogue);
        movie.ScoreEmotion = ArchiveHelper.ParseCriteriaScore(scoreEmotion);

        // İş Kuralı: Yalnızca doldurulan (0'dan büyük) ölçütlerin ortalaması alınır
        var validScores = new[]
        {
            movie.ScoreStory, movie.ScoreActing, movie.ScoreDirecting, movie.ScoreCinematography,
            movie.ScoreMusic, movie.ScoreEditing, movie.ScoreDialogue, movie.ScoreEmotion
        }
        .Where(s => s.HasValue && s.Value > 0)
        .Select(s => s!.Value)
        .ToList();

        movie.OverallRating = validScores.Any() ? Math.Round(validScores.Average(), 1) : null;
        movie.Rating = movie.OverallRating.HasValue ? (int)Math.Round(movie.OverallRating.Value * 2) : null;

        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = "Film ajandası notlarınız ve puanlarınız kaydedildi.";
        return RedirectToAction("Details", new { id = movie.Id });
    }

    // Film ajandası düzenleme formunu yükler
    [HttpGet]
    public async Task<IActionResult> EditJournal(int id)
    {
        var currentUserId = GetCurrentUserId();
        var movie = await _context.Movies
            .Include(m => m.Category)
            .Include(m => m.MediaImages)
            .FirstOrDefaultAsync(m => m.Id == id);

        if (movie == null) return NotFound();
        if (movie.CreatedByUserId != currentUserId) return RedirectToAction("AccessDenied", "Auth");

        var userMovieIds = await _context.Movies
            .Where(m => m.CreatedByUserId == currentUserId)
            .OrderBy(m => m.Id)
            .Select(m => m.Id)
            .ToListAsync();

        int entryNumber = userMovieIds.IndexOf(movie.Id) + 1;
        ViewBag.EntryNumber = entryNumber > 0 ? entryNumber : movie.Id;
        return View(movie);
    }
}