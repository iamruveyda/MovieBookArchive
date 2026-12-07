/*
 * Dosya Adı: Controllers/BookController.cs
 * Açıklama: Oturum açan her kullanıcının yalnızca kendi kişisel kitap arşivini
 *           görüntülemesini, hedef kitle/tür/tarih filtreleri ve iki kademeli sıralama
 *           ile aramasını, yazar ilişkilerini (M:N) senkronize etmesini ve detaylı
 *           okuma ajandasını yönetmesini sağlayan denetleyicidir.
 */

using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MovieBookArchive.Helpers;
using MovieBookArchive.Models;
using MovieBookArchive.Services;

namespace MovieBookArchive.Controllers;

[Authorize]
public class BookController : Controller
{
    private readonly AppDbContext _context;
    private readonly IFileUploadService _fileUploadService;

    public BookController(AppDbContext context, IFileUploadService fileUploadService)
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

    // Kitap tablosunda metin olarak tutulan CreatedAt alanını güvenli biçimde DateTime'a dönüştürür
    private static DateTime? ParseCreatedDate(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        if (DateTime.TryParse(raw.Trim(), CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt))
            return dt.Date;
        if (DateTime.TryParse(raw.Trim(), new CultureInfo("tr-TR"), DateTimeStyles.None, out var trDt))
            return trDt.Date;
        return null;
    }

    // Birincil sıralama ölçütünü LINQ sorgusuna uygular
    private static IOrderedQueryable<Book> ApplyPrimarySort(IQueryable<Book> query, string sortKey)
    {
        return sortKey switch
        {
            "CREATED_ASC" => query.OrderBy(b => b.CreatedAt).ThenBy(b => b.Id),
            "TITLE_ASC" => query.OrderBy(b => b.Title),
            "TITLE_DESC" => query.OrderByDescending(b => b.Title),
            "ORIGINAL_ASC" => query.OrderBy(b => b.OriginalTitle ?? b.Title),
            "ORIGINAL_DESC" => query.OrderByDescending(b => b.OriginalTitle ?? b.Title),
            "AUTHOR_ASC" => query.OrderBy(b => b.AuthorName ?? "ZZZ"),
            "AUTHOR_DESC" => query.OrderByDescending(b => b.AuthorName ?? ""),
            "PUBLISHER_ASC" => query.OrderBy(b => b.Publisher ?? "ZZZ"),
            "PUBLISHER_DESC" => query.OrderByDescending(b => b.Publisher ?? ""),
            "RATING_DESC" => query.OrderByDescending(b => b.OverallRating ?? -1),
            "RATING_ASC" => query.OrderBy(b => b.OverallRating ?? double.MaxValue),
            _ => query.OrderByDescending(b => b.CreatedAt).ThenByDescending(b => b.Id)
        };
    }

    // Birincil sıralamada eşitlik durumunda devreye giren ikincil sıralamayı (ThenBy) uygular
    private static IOrderedQueryable<Book> ApplySecondarySort(IOrderedQueryable<Book> query, string? sortKey)
    {
        if (string.IsNullOrWhiteSpace(sortKey)) return query.ThenByDescending(b => b.Id);

        return sortKey switch
        {
            "CREATED_DESC" => query.ThenByDescending(b => b.CreatedAt).ThenByDescending(b => b.Id),
            "CREATED_ASC" => query.ThenBy(b => b.CreatedAt).ThenBy(b => b.Id),
            "TITLE_ASC" => query.ThenBy(b => b.Title),
            "TITLE_DESC" => query.ThenByDescending(b => b.Title),
            "ORIGINAL_ASC" => query.ThenBy(b => b.OriginalTitle ?? b.Title),
            "ORIGINAL_DESC" => query.ThenByDescending(b => b.OriginalTitle ?? b.Title),
            "AUTHOR_ASC" => query.ThenBy(b => b.AuthorName ?? "ZZZ"),
            "AUTHOR_DESC" => query.ThenByDescending(b => b.AuthorName ?? ""),
            "PUBLISHER_ASC" => query.ThenBy(b => b.Publisher ?? "ZZZ"),
            "PUBLISHER_DESC" => query.ThenByDescending(b => b.Publisher ?? ""),
            "RATING_DESC" => query.ThenByDescending(b => b.OverallRating ?? -1),
            "RATING_ASC" => query.ThenBy(b => b.OverallRating ?? double.MaxValue),
            _ => query.ThenByDescending(b => b.Id)
        };
    }

    // Mevcut bir kişisel kitap koleksiyonunun yetkisini doğrular veya girilen isimle yeni koleksiyon oluşturur
    private async Task<int?> ResolveCollectionIdAsync(int? selectedCategoryId, string? newCollectionName, int? userId)
    {
        if (!string.IsNullOrWhiteSpace(newCollectionName) && userId.HasValue)
        {
            var trimmed = newCollectionName.Trim();
            var existing = await _context.Categories
                .FirstOrDefaultAsync(c => c.UserId == userId.Value && c.MediaType == "BOOK" && c.Name.ToLower() == trimmed.ToLower());

            if (existing != null) return existing.Id;

            var newCategory = new Category
            {
                UserId = userId.Value,
                Name = trimmed,
                MediaType = "BOOK"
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

    // Kitap kaydındaki yazar isimlerini ayrıştırarak Authors ve BookAuthors (M:N) tablolarıyla senkronize eder
    private async Task SyncBookAuthorRelationAsync(int bookId, string? authorNames)
    {
        var existingRelations = await _context.BookAuthors.Where(ba => ba.BookId == bookId).ToListAsync();
        _context.BookAuthors.RemoveRange(existingRelations);

        if (string.IsNullOrWhiteSpace(authorNames))
        {
            await _context.SaveChangesAsync();
            return;
        }

        var parts = authorNames.Split(new[] { ',', ';', '\n' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(a => a.Trim())
            .Where(a => !string.IsNullOrWhiteSpace(a))
            .Distinct(StringComparer.OrdinalIgnoreCase);

        foreach (var fullName in parts)
        {
            var author = await _context.Authors.FirstOrDefaultAsync(a => a.FullName.ToLower() == fullName.ToLower());
            if (author == null)
            {
                author = new Author { FullName = fullName };
                _context.Authors.Add(author);
                await _context.SaveChangesAsync();
            }

            _context.BookAuthors.Add(new BookAuthor
            {
                BookId = bookId,
                AuthorId = author.Id
            });
        }

        await _context.SaveChangesAsync();
    }

    // Kişisel kitap kataloğunu hedef kitle sekmeleri, çoklu filtreler, kapsamlı arama ve çift sıralama ile listeler
    [HttpGet]
    public async Task<IActionResult> Index(
        string? audience,
        int? categoryId,
        string? genre,
        string? publisher,
        string? addedFrom,
        string? addedTo,
        string? readFrom,
        string? readTo,
        string? coverStatus,
        string? personalTag,
        string? searchType,
        string? search,
        string? sortOrder,
        string? sortOrder2,
        string? viewMode)
    {
        var currentUserId = GetCurrentUserId();

        // Veri izolasyonu: Her kullanıcı yalnızca kendi eklediği kitapları sorgulayabilir
        var query = _context.Books
            .Include(b => b.Category)
            .Include(b => b.MediaImages)
            .Where(b => currentUserId.HasValue && b.CreatedByUserId == currentUserId.Value);

        // Üst sekme kapsamı: Genel Okur (Y), Gençlik (G) veya Çocuk (Ç) kitapları
        if (audience == "Y")
        {
            query = query.Where(b => b.TargetAudience == "Y" || (b.TargetAudience != null && b.TargetAudience.Contains("Genel")));
        }
        else if (audience == "G")
        {
            query = query.Where(b => b.TargetAudience == "G" || (b.TargetAudience != null && b.TargetAudience.Contains("Gençlik")));
        }
        else if (audience == "Ç")
        {
            query = query.Where(b => b.TargetAudience == "Ç" || b.TargetAudience == "C" || (b.TargetAudience != null && b.TargetAudience.Contains("Çocuk")));
        }

        if (categoryId.HasValue)
            query = query.Where(b => b.CategoryId == categoryId.Value);

        if (!string.IsNullOrWhiteSpace(genre))
            query = query.Where(b => b.Genre != null && b.Genre.Contains(genre));

        if (!string.IsNullOrWhiteSpace(publisher))
            query = query.Where(b => b.Publisher == publisher);

        if (coverStatus == "MISSING")
            query = query.Where(b => string.IsNullOrEmpty(b.CoverImage) && !b.MediaImages.Any());
        else if (coverStatus == "HAS_COVER")
            query = query.Where(b => !string.IsNullOrEmpty(b.CoverImage) || b.MediaImages.Any());

        if (!string.IsNullOrWhiteSpace(personalTag))
        {
            var tagQ = personalTag.Trim().ToLower();
            query = query.Where(b =>
                (b.PersonalTags != null && b.PersonalTags.ToLower().Contains(tagQ)) ||
                (b.MoodTags != null && b.MoodTags.ToLower().Contains(tagQ)));
        }

        // Seçilen arama kapsamına (Kitap/Yazar, Seri veya Etiket) göre filtreleme
        var activeSearchType = string.IsNullOrWhiteSpace(searchType) ? "GENERAL" : searchType;
        if (!string.IsNullOrWhiteSpace(search))
        {
            var q = search.Trim().ToLower();
            if (activeSearchType == "SERIES")
            {
                query = query.Where(b => b.SeriesName != null && b.SeriesName.ToLower().Contains(q));
            }
            else if (activeSearchType == "TAG")
            {
                query = query.Where(b =>
                    (b.PersonalTags != null && b.PersonalTags.ToLower().Contains(q)) ||
                    (b.MoodTags != null && b.MoodTags.ToLower().Contains(q)));
            }
            else
            {
                query = query.Where(b =>
                    b.Title.ToLower().Contains(q) ||
                    (b.OriginalTitle != null && b.OriginalTitle.ToLower().Contains(q)) ||
                    (b.AuthorName != null && b.AuthorName.ToLower().Contains(q)));
            }
        }

        var primarySort = string.IsNullOrWhiteSpace(sortOrder) ? "CREATED_DESC" : sortOrder;
        var orderedQuery = ApplyPrimarySort(query, primarySort);
        orderedQuery = ApplySecondarySort(orderedQuery, sortOrder2);

        var books = await orderedQuery.ToListAsync();

        // Metin olarak saklanan eklenme ve okunma tarihlerini ortak ArchiveHelper ile aralık kontrolünden geçirir
        var parsedAddedFrom = ArchiveHelper.ParseTurkishFilterDate(addedFrom);
        var parsedAddedTo = ArchiveHelper.ParseTurkishFilterDate(addedTo);
        if (parsedAddedFrom.HasValue || parsedAddedTo.HasValue)
        {
            books = books.Where(b =>
            {
                var created = ParseCreatedDate(b.CreatedAt);
                if (!created.HasValue) return false;
                if (parsedAddedFrom.HasValue && created.Value < parsedAddedFrom.Value) return false;
                if (parsedAddedTo.HasValue && created.Value > parsedAddedTo.Value) return false;
                return true;
            }).ToList();
        }

        var parsedReadFrom = ArchiveHelper.ParseTurkishFilterDate(readFrom);
        var parsedReadTo = ArchiveHelper.ParseTurkishFilterDate(readTo);
        if (parsedReadFrom.HasValue || parsedReadTo.HasValue)
        {
            books = books.Where(b =>
            {
                var range = ArchiveHelper.ParseFlexibleDateRange(b.ReadDate);
                if (!range.HasValue) return false;
                if (parsedReadFrom.HasValue && range.Value.End < parsedReadFrom.Value) return false;
                if (parsedReadTo.HasValue && range.Value.Start > parsedReadTo.Value) return false;
                return true;
            }).ToList();
        }

        ViewBag.AvailablePublishers = await _context.Books
            .Where(b => currentUserId.HasValue && b.CreatedByUserId == currentUserId.Value && b.Publisher != null && b.Publisher != "")
            .Select(b => b.Publisher!)
            .Distinct()
            .OrderBy(p => p)
            .ToListAsync();

        ViewBag.Categories = await _context.Categories
            .Where(c => c.MediaType == "BOOK" && c.UserId == currentUserId)
            .OrderBy(c => c.Name)
            .ToListAsync();

        ViewBag.ExistingSeries = await _context.Books
            .Where(b => currentUserId.HasValue && b.CreatedByUserId == currentUserId.Value && b.SeriesName != null && b.SeriesName != "")
            .Select(b => b.SeriesName!)
            .Distinct()
            .OrderBy(s => s)
            .ToListAsync();

        ViewBag.SelectedAudience = audience;
        ViewBag.SelectedCategoryId = categoryId;
        ViewBag.SelectedGenre = genre;
        ViewBag.SelectedPublisher = publisher;
        ViewBag.AddedFrom = parsedAddedFrom?.ToString("dd.MM.yyyy");
        ViewBag.AddedTo = parsedAddedTo?.ToString("dd.MM.yyyy");
        ViewBag.ReadFrom = parsedReadFrom?.ToString("dd.MM.yyyy");
        ViewBag.ReadTo = parsedReadTo?.ToString("dd.MM.yyyy");
        ViewBag.SelectedCoverStatus = coverStatus;
        ViewBag.PersonalTag = personalTag;
        ViewBag.SearchType = activeSearchType;
        ViewBag.SearchQuery = search;
        ViewBag.SortOrder = primarySort;
        ViewBag.SortOrder2 = sortOrder2 ?? "";
        ViewBag.ViewMode = string.IsNullOrWhiteSpace(viewMode) ? "GRID" : viewMode;
        return View(books);
    }

    // Yeni kitap ekleme formunda ortak kitap öneri havuzundan otomatik tamamlama önerileri döndürür
    [HttpGet]
    public async Task<IActionResult> SearchSuggestions(string q)
    {
        if (string.IsNullOrWhiteSpace(q) || q.Trim().Length < 2)
        {
            return Json(Array.Empty<object>());
        }

        var term = q.Trim().ToLower();
        var matches = await _context.ReferenceBooks
            .Where(r =>
                r.LocalTitle.ToLower().Contains(term) ||
                (r.OriginalTitle != null && r.OriginalTitle.ToLower().Contains(term)) ||
                (r.AuthorName != null && r.AuthorName.ToLower().Contains(term)) ||
                (r.SeriesName != null && r.SeriesName.ToLower().Contains(term)))
            .OrderBy(r => r.LocalTitle)
            .Take(8)
            .Select(r => new
            {
                r.Id,
                r.TargetAudience,
                r.SeriesNo,
                r.BookGenre,
                r.AuthorName,
                r.LocalTitle,
                r.OriginalTitle,
                r.SeriesName,
                r.Publisher,
                r.EditionInfo,
                r.PageCount,
                r.Translator,
                r.EditorName,
                r.Illustrator,
                r.Language
            })
            .ToListAsync();

        return Json(matches);
    }

    // Kullanıcının kişisel arşivine yeni kitap, çoklu kapak galerisi ve yazar ilişkilerini kaydeder
    [HttpPost]
    public async Task<IActionResult> Create(
        string? targetAudience,
        int? seriesNo,
        List<string>? genres,
        string? authorName,
        string title,
        string? originalTitle,
        string? seriesName,
        string? publisher,
        string? editionDate,
        int? pageCount,
        string? translator,
        string? editorName,
        string? illustrator,
        string? language,
        int? categoryId,
        string? newCollectionName,
        int? referenceBookId,
        List<IFormFile>? coverFiles)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(title))
            {
                return Json(new { success = false, message = "Kitap adı zorunludur." });
            }

            var currentUserId = GetCurrentUserId();
            var encodedImages = await _fileUploadService.SaveMultipleImagesAsync(coverFiles, null, "book");
            var resolvedCategoryId = await ResolveCollectionIdAsync(categoryId, newCollectionName, currentUserId);

            var book = new Book
            {
                TargetAudience = string.IsNullOrWhiteSpace(targetAudience) ? "Y" : targetAudience.Trim(),
                SeriesNo = seriesNo,
                SeriesCode = seriesNo?.ToString(),
                Genre = genres != null && genres.Any() ? string.Join(", ", genres.Distinct()) : null,
                AuthorName = string.IsNullOrWhiteSpace(authorName) ? null : authorName.Trim(),
                Title = title.Trim(),
                OriginalTitle = string.IsNullOrWhiteSpace(originalTitle) ? null : originalTitle.Trim(),
                SeriesName = string.IsNullOrWhiteSpace(seriesName) ? null : seriesName.Trim(),
                Publisher = string.IsNullOrWhiteSpace(publisher) ? null : publisher.Trim(),
                EditionDate = string.IsNullOrWhiteSpace(editionDate) ? null : editionDate.Trim(),
                PageCount = pageCount,
                Translator = string.IsNullOrWhiteSpace(translator) ? null : translator.Trim(),
                EditorName = string.IsNullOrWhiteSpace(editorName) ? null : editorName.Trim(),
                Illustrator = string.IsNullOrWhiteSpace(illustrator) ? null : illustrator.Trim(),
                Language = string.IsNullOrWhiteSpace(language) ? "TR" : language.Trim().ToUpper(),
                CategoryId = resolvedCategoryId,
                CoverImage = encodedImages.FirstOrDefault(),
                CreatedByUserId = currentUserId,
                CreatedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm"),
                ReadStatus = "READ"
            };

            // Kullanıcı kapak yüklemediyse ortak kitap öneri havuzundaki eşleşen kapağı otomatik aktarır
            if (string.IsNullOrEmpty(book.CoverImage))
            {
                ReferenceBook? matchedRef = null;
                if (referenceBookId.HasValue)
                {
                    matchedRef = await _context.ReferenceBooks.FirstOrDefaultAsync(r => r.Id == referenceBookId.Value && r.CoverImage != null);
                }
                matchedRef ??= await _context.ReferenceBooks.FirstOrDefaultAsync(r => r.LocalTitle.ToLower() == book.Title.ToLower() && r.CoverImage != null);

                if (matchedRef != null)
                {
                    book.CoverImage = matchedRef.CoverImage;
                    encodedImages.Add(matchedRef.CoverImage!);
                }
            }

            _context.Books.Add(book);
            await _context.SaveChangesAsync();

            for (int i = 0; i < encodedImages.Count; i++)
            {
                _context.MediaImages.Add(new MediaImage
                {
                    MediaType = "BOOK",
                    BookId = book.Id,
                    ImagePath = encodedImages[i],
                    IsPrimary = i == 0 ? 1 : 0
                });
            }

            await _context.SaveChangesAsync();
            await SyncBookAuthorRelationAsync(book.Id, book.AuthorName);

            return Json(new { success = true, message = "Kitap kişisel arşivinize kaydedildi." });
        }
        catch (Exception ex)
        {
            var detail = ex.InnerException?.Message ?? ex.Message;
            return Json(new { success = false, message = $"Kayıt hatası: {detail}" });
        }
    }

    // Yalnızca kitap sahibinin künye bilgilerini güncellemesini, yeni kapak eklemesini ve yazar bağlarını yenilemesini sağlar
    [HttpPost]
    public async Task<IActionResult> Edit(
        int id,
        string? targetAudience,
        int? seriesNo,
        List<string>? genres,
        string? authorName,
        string title,
        string? originalTitle,
        string? seriesName,
        string? publisher,
        string? editionDate,
        int? pageCount,
        string? translator,
        string? editorName,
        string? illustrator,
        string? language,
        int? categoryId,
        string? newCollectionName,
        List<IFormFile>? coverFiles)
    {
        try
        {
            var book = await _context.Books
                .Include(b => b.MediaImages)
                .FirstOrDefaultAsync(b => b.Id == id);

            if (book == null)
                return Json(new { success = false, message = "Güncellenecek kitap bulunamadı." });

            var currentUserId = GetCurrentUserId();
            if (book.CreatedByUserId != currentUserId)
                return Json(new { success = false, message = "Yalnızca kendi kişisel kitaplarınızı düzenleyebilirsiniz." });

            var newImages = await _fileUploadService.SaveMultipleImagesAsync(coverFiles, null, "book");
            if (newImages.Any())
            {
                bool hasPrimary = book.MediaImages.Any(img => img.IsPrimary == 1);
                for (int i = 0; i < newImages.Count; i++)
                {
                    bool makePrimary = !hasPrimary && i == 0;
                    _context.MediaImages.Add(new MediaImage
                    {
                        MediaType = "BOOK",
                        BookId = book.Id,
                        ImagePath = newImages[i],
                        IsPrimary = makePrimary ? 1 : 0
                    });
                    if (makePrimary) book.CoverImage = newImages[i];
                }
            }

            book.TargetAudience = string.IsNullOrWhiteSpace(targetAudience) ? "Y" : targetAudience.Trim();
            book.SeriesNo = seriesNo;
            book.SeriesCode = seriesNo?.ToString();
            book.Genre = genres != null && genres.Any() ? string.Join(", ", genres.Distinct()) : null;
            book.AuthorName = string.IsNullOrWhiteSpace(authorName) ? null : authorName.Trim();
            book.Title = title.Trim();
            book.OriginalTitle = string.IsNullOrWhiteSpace(originalTitle) ? null : originalTitle.Trim();
            book.SeriesName = string.IsNullOrWhiteSpace(seriesName) ? null : seriesName.Trim();
            book.Publisher = string.IsNullOrWhiteSpace(publisher) ? null : publisher.Trim();
            book.EditionDate = string.IsNullOrWhiteSpace(editionDate) ? null : editionDate.Trim();
            book.PageCount = pageCount;
            book.Translator = string.IsNullOrWhiteSpace(translator) ? null : translator.Trim();
            book.EditorName = string.IsNullOrWhiteSpace(editorName) ? null : editorName.Trim();
            book.Illustrator = string.IsNullOrWhiteSpace(illustrator) ? null : illustrator.Trim();
            book.Language = string.IsNullOrWhiteSpace(language) ? "TR" : language.Trim().ToUpper();
            book.CategoryId = await ResolveCollectionIdAsync(categoryId, newCollectionName, currentUserId);

            await _context.SaveChangesAsync();
            await SyncBookAuthorRelationAsync(book.Id, book.AuthorName);

            return Json(new { success = true, message = "Kitap bilgileri güncellendi." });
        }
        catch (Exception ex)
        {
            var detail = ex.InnerException?.Message ?? ex.Message;
            return Json(new { success = false, message = $"Güncelleme hatası: {detail}" });
        }
    }

    // Çoklu kapak galerisindeki seçilen görseli kitabın ana kapağı olarak sabitler
    [HttpPost]
    public async Task<IActionResult> SetPrimaryCover(int bookId, int imageId)
    {
        var book = await _context.Books.Include(b => b.MediaImages).FirstOrDefaultAsync(b => b.Id == bookId);
        if (book == null) return Json(new { success = false, message = "Kitap bulunamadı." });

        var currentUserId = GetCurrentUserId();
        if (book.CreatedByUserId != currentUserId)
            return Json(new { success = false, message = "Yalnızca kendi kitaplarınızın kapağını değiştirebilirsiniz." });

        foreach (var img in book.MediaImages)
        {
            img.IsPrimary = img.Id == imageId ? 1 : 0;
            if (img.Id == imageId) book.CoverImage = img.ImagePath;
        }

        await _context.SaveChangesAsync();
        return Json(new { success = true, message = "Ana kitap kapağı sabitlendi." });
    }

    // Kitabı, galerisindeki görselleri ve yazar ara tablo kayıtlarını kullanıcının arşivinden kalıcı olarak siler
    [HttpPost]
    public async Task<IActionResult> Delete(int id)
    {
        var book = await _context.Books
            .Include(b => b.MediaImages)
            .Include(b => b.BookAuthors)
            .FirstOrDefaultAsync(b => b.Id == id);

        if (book == null) return Json(new { success = false, message = "Kitap bulunamadı." });

        var currentUserId = GetCurrentUserId();
        if (book.CreatedByUserId != currentUserId)
            return Json(new { success = false, message = "Yalnızca kendi eklediğiniz kitapları silebilirsiniz." });

        _context.BookAuthors.RemoveRange(book.BookAuthors);
        _context.MediaImages.RemoveRange(book.MediaImages);
        _context.Books.Remove(book);
        await _context.SaveChangesAsync();

        return Json(new { success = true, message = "Kitap kişisel arşivinizden silindi." });
    }

    // Okuma ajandası detay sayfasını açar ve kullanıcının kendi arşivindeki kayıt sıra numarasını hesaplar
    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var currentUserId = GetCurrentUserId();
        var book = await _context.Books
            .Include(b => b.Category)
            .Include(b => b.MediaImages)
            .FirstOrDefaultAsync(b => b.Id == id);

        if (book == null) return NotFound();
        if (book.CreatedByUserId != currentUserId) return RedirectToAction("AccessDenied", "Auth");

        var userBookIds = await _context.Books
            .Where(b => b.CreatedByUserId == book.CreatedByUserId)
            .OrderBy(b => b.Id)
            .Select(b => b.Id)
            .ToListAsync();

        int entryNumber = userBookIds.IndexOf(book.Id) + 1;
        ViewBag.EntryNumber = entryNumber > 0 ? entryNumber : book.Id;
        return View(book);
    }

    // Okuma ajandası düzenleme formunu yükler
    [HttpGet]
    public async Task<IActionResult> EditJournal(int id)
    {
        var currentUserId = GetCurrentUserId();
        var book = await _context.Books
            .Include(b => b.Category)
            .Include(b => b.MediaImages)
            .FirstOrDefaultAsync(b => b.Id == id);

        if (book == null) return NotFound();
        if (book.CreatedByUserId != currentUserId) return RedirectToAction("AccessDenied", "Auth");

        var userBookIds = await _context.Books
            .Where(b => b.CreatedByUserId == currentUserId)
            .OrderBy(b => b.Id)
            .Select(b => b.Id)
            .ToListAsync();

        int entryNumber = userBookIds.IndexOf(book.Id) + 1;
        ViewBag.EntryNumber = entryNumber > 0 ? entryNumber : book.Id;
        return View(book);
    }

    // Okuma notlarını, alıntıları ve 8 kriterli puanlamayı (ortalamasını hesaplayarak) kaydeder
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveJournal(
        int id,
        string? finishDay,
        string? finishMonth,
        string? finishYear,
        string? recommendTo,
        List<string>? moodTags,
        string? personalTags,
        string? favoriteCharacter,
        string? memorableQuote,
        string? shortSummary,
        string? personalReview,
        string? scorePlot,
        string? scoreCharacters,
        string? scoreStyle,
        string? scoreAtmosphere,
        string? scorePacing,
        string? scoreDialogue,
        string? scoreEmotion,
        string? scoreTranslation)
    {
        var currentUserId = GetCurrentUserId();
        var book = await _context.Books.FirstOrDefaultAsync(b => b.Id == id);

        if (book == null) return NotFound();
        if (book.CreatedByUserId != currentUserId) return RedirectToAction("AccessDenied", "Auth");

        var dateParts = new List<string>();
        if (!string.IsNullOrWhiteSpace(finishDay) && !string.IsNullOrWhiteSpace(finishMonth))
            dateParts.Add(finishDay.Trim());
        if (!string.IsNullOrWhiteSpace(finishMonth))
            dateParts.Add(finishMonth.Trim());
        if (!string.IsNullOrWhiteSpace(finishYear))
            dateParts.Add(finishYear.Trim());
        book.ReadDate = dateParts.Any() ? string.Join(" ", dateParts) : null;

        book.RecommendTo = string.IsNullOrWhiteSpace(recommendTo) ? null : recommendTo.Trim();
        book.MoodTags = moodTags != null && moodTags.Any() ? string.Join(", ", moodTags.Distinct()) : null;
        book.PersonalTags = string.IsNullOrWhiteSpace(personalTags) ? null : personalTags.Trim();
        book.FavoriteCharacter = string.IsNullOrWhiteSpace(favoriteCharacter) ? null : favoriteCharacter.Trim();
        book.MemorableQuote = string.IsNullOrWhiteSpace(memorableQuote) ? null : memorableQuote.Trim();
        book.ShortSummary = string.IsNullOrWhiteSpace(shortSummary) ? null : shortSummary.Trim();
        book.PersonalReview = string.IsNullOrWhiteSpace(personalReview) ? null : personalReview.Trim();

        // 8 değerlendirme ölçütü yarımşar puan hassasiyetinde ortak ArchiveHelper ile ayrıştırılır
        book.ScorePlot = ArchiveHelper.ParseCriteriaScore(scorePlot);
        book.ScoreCharacters = ArchiveHelper.ParseCriteriaScore(scoreCharacters);
        book.ScoreStyle = ArchiveHelper.ParseCriteriaScore(scoreStyle);
        book.ScoreAtmosphere = ArchiveHelper.ParseCriteriaScore(scoreAtmosphere);
        book.ScorePacing = ArchiveHelper.ParseCriteriaScore(scorePacing);
        book.ScoreDialogue = ArchiveHelper.ParseCriteriaScore(scoreDialogue);
        book.ScoreEmotion = ArchiveHelper.ParseCriteriaScore(scoreEmotion);
        book.ScoreTranslation = ArchiveHelper.ParseCriteriaScore(scoreTranslation);

        // İş Kuralı: Yalnızca doldurulan (0'dan büyük) ölçütlerin ortalaması alınır
        var validScores = new[]
        {
            book.ScorePlot, book.ScoreCharacters, book.ScoreStyle, book.ScoreAtmosphere,
            book.ScorePacing, book.ScoreDialogue, book.ScoreEmotion, book.ScoreTranslation
        }
        .Where(s => s.HasValue && s.Value > 0)
        .Select(s => s!.Value)
        .ToList();

        book.OverallRating = validScores.Any() ? Math.Round(validScores.Average(), 1) : null;
        book.Rating = book.OverallRating.HasValue ? (int)Math.Round(book.OverallRating.Value * 2) : null;

        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = "Okuma ajandası notlarınız ve puanlarınız kaydedildi.";
        return RedirectToAction("Details", new { id = book.Id });
    }
}