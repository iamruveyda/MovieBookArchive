/*
 * Dosya Adı: Controllers/ReferenceBookController.cs
 * Açıklama: Yalnızca Yönetici (Admin) ve Editör (Editor) rollerinin ortak kitap öneri havuzunu
 *           yönetmesini, mükerrer baskı kontrolüyle (Kitap + Yazar + Yayınevi) yeni kayıt
 *           eklemesini ve kullanıcıların kişisel arşivlerinden yalnızca künye/baskı bilgilerini
 *           (okuma notları ve puanlar gizli) havuza aktarmasını sağlayan denetleyicidir.
 */

using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MovieBookArchive.Models;
using MovieBookArchive.Services;

namespace MovieBookArchive.Controllers;

[Authorize(Roles = "Admin,Editor")]
public class ReferenceBookController : Controller
{
    private readonly AppDbContext _context;
    private readonly IFileUploadService _fileUploadService;

    public ReferenceBookController(AppDbContext context, IFileUploadService fileUploadService)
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

    // Mükerrer baskı kontrolü için metni yalnızca harf ve rakamlara indirger
    private static string NormalizeKey(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return string.Empty;
        return new string(text.Trim().ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());
    }

    // Ortak kitap öneri havuzunu ve kullanıcı katkılarından yalnızca katalog/baskı bilgilerini listeler
    [HttpGet]
    public async Task<IActionResult> Index(
        string? filter,
        string? audience,
        string? genre,
        string? publisher,
        string? coverStatus,
        string? search)
    {
        var currentUserId = GetCurrentUserId();
        var refQuery = _context.ReferenceBooks.AsQueryable();

        if (filter == "MINE" && currentUserId.HasValue)
            refQuery = refQuery.Where(r => r.CreatedByUserId == currentUserId.Value);

        if (!string.IsNullOrWhiteSpace(audience))
            refQuery = refQuery.Where(r => r.TargetAudience == audience);

        if (!string.IsNullOrWhiteSpace(genre))
            refQuery = refQuery.Where(r => r.BookGenre != null && r.BookGenre.Contains(genre));

        if (!string.IsNullOrWhiteSpace(publisher))
            refQuery = refQuery.Where(r => r.Publisher == publisher);

        if (coverStatus == "MISSING")
            refQuery = refQuery.Where(r => string.IsNullOrEmpty(r.CoverImage));
        else if (coverStatus == "HAS_COVER")
            refQuery = refQuery.Where(r => !string.IsNullOrEmpty(r.CoverImage));

        if (!string.IsNullOrWhiteSpace(search))
        {
            var q = search.Trim().ToLower();
            refQuery = refQuery.Where(r =>
                r.LocalTitle.ToLower().Contains(q) ||
                (r.OriginalTitle != null && r.OriginalTitle.ToLower().Contains(q)) ||
                (r.AuthorName != null && r.AuthorName.ToLower().Contains(q)) ||
                (r.SeriesName != null && r.SeriesName.ToLower().Contains(q)));
        }

        var refBooks = await refQuery.OrderByDescending(r => r.Id).ToListAsync();

        // Gizlilik Kuralı: Kullanıcıların okuma notları, puanları ve özel etiketleri projekte edilmez
        var userContributions = await _context.Books
            .Include(b => b.CreatedByUser)
            .Include(b => b.MediaImages)
            .Where(b => b.CreatedByUserId != null)
            .OrderByDescending(b => b.Id)
            .Select(b => new Book
            {
                Id = b.Id,
                TargetAudience = b.TargetAudience,
                SeriesNo = b.SeriesNo,
                Genre = b.Genre,
                AuthorName = b.AuthorName,
                Title = b.Title,
                OriginalTitle = b.OriginalTitle,
                SeriesName = b.SeriesName,
                Publisher = b.Publisher,
                EditionDate = b.EditionDate,
                PageCount = b.PageCount,
                Translator = b.Translator,
                EditorName = b.EditorName,
                Illustrator = b.Illustrator,
                Language = b.Language,
                CoverImage = b.CoverImage,
                CreatedByUser = b.CreatedByUser,
                MediaImages = b.MediaImages
            })
            .ToListAsync();

        ViewBag.UserContributions = userContributions;
        ViewBag.AvailablePublishers = await _context.ReferenceBooks
            .Where(r => r.Publisher != null && r.Publisher != "")
            .Select(r => r.Publisher!)
            .Distinct()
            .OrderBy(p => p)
            .ToListAsync();

        ViewBag.ExistingSeries = await _context.ReferenceBooks
            .Where(r => r.SeriesName != null && r.SeriesName != "")
            .Select(r => r.SeriesName!)
            .Distinct()
            .OrderBy(s => s)
            .ToListAsync();

        ViewBag.SelectedFilter = filter;
        ViewBag.SelectedAudience = audience;
        ViewBag.SelectedGenre = genre;
        ViewBag.SelectedPublisher = publisher;
        ViewBag.SelectedCoverStatus = coverStatus;
        ViewBag.SearchQuery = search;
        return View(refBooks);
    }

    // Ortak kitap öneri havuzuna (Kitap + Yazar + Yayınevi bazlı mükerrer baskı kontrolüyle) yeni kitap ekler
    [HttpPost]
    public async Task<IActionResult> Create(
        string? targetAudience,
        int? seriesNo,
        List<string>? genres,
        string? authorName,
        string localTitle,
        string? originalTitle,
        string? seriesName,
        string? publisher,
        string? editionInfo,
        int? pageCount,
        string? translator,
        string? editorName,
        string? illustrator,
        string? language,
        List<IFormFile>? coverFiles)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(localTitle))
                return Json(new { success = false, message = "Kitabın yerel adı zorunludur." });

            string keyTitle = NormalizeKey(localTitle);
            string keyAuthor = NormalizeKey(authorName);
            string keyPublisher = NormalizeKey(publisher);

            var existingRefs = await _context.ReferenceBooks
                .Select(r => new { r.LocalTitle, r.AuthorName, r.Publisher })
                .ToListAsync();

            // İş Kuralı: Aynı kitabın farklı yayınevi baskılarına izin verilir, aynı baskı engellenir
            bool duplicateEdition = existingRefs.Any(r =>
                NormalizeKey(r.LocalTitle) == keyTitle &&
                NormalizeKey(r.AuthorName) == keyAuthor &&
                NormalizeKey(r.Publisher) == keyPublisher);

            if (duplicateEdition)
                return Json(new { success = false, message = $"'{localTitle.Trim()}' ({publisher ?? "Aynı Baskı"}) öneri havuzunda zaten mevcut." });

            var encodedImages = await _fileUploadService.SaveMultipleImagesAsync(coverFiles, null, "book");

            var refBook = new ReferenceBook
            {
                TargetAudience = string.IsNullOrWhiteSpace(targetAudience) ? "Y" : targetAudience.Trim(),
                SeriesNo = seriesNo,
                BookGenre = genres != null && genres.Any() ? string.Join(", ", genres.Distinct()) : null,
                AuthorName = string.IsNullOrWhiteSpace(authorName) ? null : authorName.Trim(),
                LocalTitle = localTitle.Trim(),
                OriginalTitle = string.IsNullOrWhiteSpace(originalTitle) ? null : originalTitle.Trim(),
                SeriesName = string.IsNullOrWhiteSpace(seriesName) ? null : seriesName.Trim(),
                Publisher = string.IsNullOrWhiteSpace(publisher) ? null : publisher.Trim(),
                EditionInfo = string.IsNullOrWhiteSpace(editionInfo) ? null : editionInfo.Trim(),
                PageCount = pageCount,
                Translator = string.IsNullOrWhiteSpace(translator) ? null : translator.Trim(),
                EditorName = string.IsNullOrWhiteSpace(editorName) ? null : editorName.Trim(),
                Illustrator = string.IsNullOrWhiteSpace(illustrator) ? null : illustrator.Trim(),
                Language = string.IsNullOrWhiteSpace(language) ? "TR" : language.Trim().ToUpper(),
                CoverImage = encodedImages.FirstOrDefault(),
                CreatedByUserId = GetCurrentUserId()
            };

            _context.ReferenceBooks.Add(refBook);
            await _context.SaveChangesAsync();
            return Json(new { success = true, message = "Kitap ortak öneri havuzuna eklendi." });
        }
        catch (Exception ex)
        {
            var detail = ex.InnerException?.Message ?? ex.Message;
            return Json(new { success = false, message = $"Kayıt hatası: {detail}" });
        }
    }

    // Ortak öneri havuzundaki bir kitabı günceller (kullanıcıların kendi arşiv kayıtlarını etkilemez)
    [HttpPost]
    public async Task<IActionResult> Edit(
        int id,
        string? targetAudience,
        int? seriesNo,
        List<string>? genres,
        string? authorName,
        string localTitle,
        string? originalTitle,
        string? seriesName,
        string? publisher,
        string? editionInfo,
        int? pageCount,
        string? translator,
        string? editorName,
        string? illustrator,
        string? language,
        List<IFormFile>? coverFiles)
    {
        try
        {
            var refBook = await _context.ReferenceBooks.FindAsync(id);
            if (refBook == null)
                return Json(new { success = false, message = "Öneri havuzu kaydı bulunamadı." });

            var newImages = await _fileUploadService.SaveMultipleImagesAsync(coverFiles, null, "book");
            if (newImages.Any())
                refBook.CoverImage = newImages.First();

            refBook.TargetAudience = string.IsNullOrWhiteSpace(targetAudience) ? "Y" : targetAudience.Trim();
            refBook.SeriesNo = seriesNo;
            refBook.BookGenre = genres != null && genres.Any() ? string.Join(", ", genres.Distinct()) : null;
            refBook.AuthorName = string.IsNullOrWhiteSpace(authorName) ? null : authorName.Trim();
            refBook.LocalTitle = localTitle.Trim();
            refBook.OriginalTitle = string.IsNullOrWhiteSpace(originalTitle) ? null : originalTitle.Trim();
            refBook.SeriesName = string.IsNullOrWhiteSpace(seriesName) ? null : seriesName.Trim();
            refBook.Publisher = string.IsNullOrWhiteSpace(publisher) ? null : publisher.Trim();
            refBook.EditionInfo = string.IsNullOrWhiteSpace(editionInfo) ? null : editionInfo.Trim();
            refBook.PageCount = pageCount;
            refBook.Translator = string.IsNullOrWhiteSpace(translator) ? null : translator.Trim();
            refBook.EditorName = string.IsNullOrWhiteSpace(editorName) ? null : editorName.Trim();
            refBook.Illustrator = string.IsNullOrWhiteSpace(illustrator) ? null : illustrator.Trim();
            refBook.Language = string.IsNullOrWhiteSpace(language) ? "TR" : language.Trim().ToUpper();

            await _context.SaveChangesAsync();
            return Json(new { success = true, message = "Öneri havuzu kitap bilgileri güncellendi." });
        }
        catch (Exception ex)
        {
            var detail = ex.InnerException?.Message ?? ex.Message;
            return Json(new { success = false, message = $"Güncelleme hatası: {detail}" });
        }
    }

    // Kullanıcının eklediği bir kitabı bağımsız baskı kopyası olarak ortak öneri havuzuna aktarır
    [HttpPost]
    public async Task<IActionResult> ImportFromUserBook(int userBookId)
    {
        var userBook = await _context.Books
            .Include(b => b.MediaImages)
            .FirstOrDefaultAsync(b => b.Id == userBookId);

        if (userBook == null)
            return Json(new { success = false, message = "Kaynak kitap kaydı bulunamadı." });

        string keyTitle = NormalizeKey(userBook.Title);
        string keyAuthor = NormalizeKey(userBook.AuthorName);
        string keyPublisher = NormalizeKey(userBook.Publisher);

        var existingRefs = await _context.ReferenceBooks
            .Select(r => new { r.LocalTitle, r.AuthorName, r.Publisher })
            .ToListAsync();

        if (existingRefs.Any(r =>
            NormalizeKey(r.LocalTitle) == keyTitle &&
            NormalizeKey(r.AuthorName) == keyAuthor &&
            NormalizeKey(r.Publisher) == keyPublisher))
        {
            return Json(new { success = false, message = "Bu kitabın aynı yayınevi baskısı öneri havuzunda zaten mevcut." });
        }

        var selectedCover = userBook.MediaImages
            .OrderByDescending(i => i.IsPrimary)
            .FirstOrDefault()?.ImagePath ?? userBook.CoverImage;

        _context.ReferenceBooks.Add(new ReferenceBook
        {
            TargetAudience = userBook.TargetAudience ?? "Y",
            SeriesNo = userBook.SeriesNo,
            BookGenre = userBook.Genre,
            AuthorName = userBook.AuthorName,
            LocalTitle = userBook.Title,
            OriginalTitle = userBook.OriginalTitle,
            SeriesName = userBook.SeriesName,
            Publisher = userBook.Publisher,
            EditionInfo = userBook.EditionDate,
            PageCount = userBook.PageCount,
            Translator = userBook.Translator,
            EditorName = userBook.EditorName,
            Illustrator = userBook.Illustrator,
            Language = userBook.Language ?? "TR",
            CoverImage = selectedCover,
            CreatedByUserId = GetCurrentUserId()
        });

        await _context.SaveChangesAsync();
        return Json(new { success = true, message = $"'{userBook.Title}' kitap öneri havuzuna bağımsız kopya olarak aktarıldı." });
    }

    // Kullanıcının yüklediği kapak görselini mevcut öneri havuzu kitap kaydına kopyalar
    [HttpPost]
    public async Task<IActionResult> CopyCoverToReference(int userBookId, int referenceBookId)
    {
        var userBook = await _context.Books.Include(b => b.MediaImages).FirstOrDefaultAsync(b => b.Id == userBookId);
        var refBook = await _context.ReferenceBooks.FindAsync(referenceBookId);

        if (userBook == null || refBook == null)
            return Json(new { success = false, message = "Kitap veya öneri havuzu kaydı bulunamadı." });

        var cover = userBook.MediaImages.OrderByDescending(i => i.IsPrimary).FirstOrDefault()?.ImagePath ?? userBook.CoverImage;
        if (string.IsNullOrEmpty(cover))
            return Json(new { success = false, message = "Kullanıcı kaydında kopyalanacak kapak bulunmuyor." });

        refBook.CoverImage = cover;
        await _context.SaveChangesAsync();
        return Json(new { success = true, message = $"'{refBook.LocalTitle}' için kullanıcı kapağı öneri havuzuna kopyalandı." });
    }

    // Ortak öneri havuzundan kitap kaydını siler
    [HttpPost]
    public async Task<IActionResult> Delete(int id)
    {
        var refBook = await _context.ReferenceBooks.FindAsync(id);
        if (refBook == null) return Json(new { success = false, message = "Öneri havuzu kaydı bulunamadı." });

        _context.ReferenceBooks.Remove(refBook);
        await _context.SaveChangesAsync();
        return Json(new { success = true, message = "Kitap öneri havuzundan kaldırıldı." });
    }
}