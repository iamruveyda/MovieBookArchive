/*
 * Dosya Adı: Controllers/CategoryController.cs
 * Açıklama: Oturum açan her kullanıcının yalnızca kendi kişisel film ve kitap koleksiyonlarını
 *           oluşturmasını, düzenlemesini ve silmesini yöneten denetleyicidir.
 */

using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MovieBookArchive.Models;

namespace MovieBookArchive.Controllers;

[Authorize]
public class CategoryController : Controller
{
    private readonly AppDbContext _context;

    public CategoryController(AppDbContext context)
    {
        _context = context;
    }

    // Aktif oturum çerezinden kullanıcının veritabanı ID'sini okur
    private int? GetCurrentUserId()
    {
        var claimVal = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        return int.TryParse(claimVal, out int userId) ? userId : null;
    }

    // Kullanıcının kendi film veya kitap koleksiyonlarını ve içlerindeki eserleri getirir
    [HttpGet]
    public async Task<IActionResult> Index(string? mediaType, string? viewMode)
    {
        var currentUserId = GetCurrentUserId();
        if (!currentUserId.HasValue) return RedirectToAction("Login", "Auth");

        var activeTab = (mediaType == "BOOK") ? "BOOK" : "MOVIE";

        // Veri izolasyonu: Yalnızca oturum açan kullanıcıya ait koleksiyonlar ve eserler sorgulanır
        var userCollections = await _context.Categories
            .Where(c => c.UserId == currentUserId.Value)
            .Include(c => c.Movies.Where(m => m.CreatedByUserId == currentUserId.Value))
                .ThenInclude(m => m.MediaImages)
            .Include(c => c.Books.Where(b => b.CreatedByUserId == currentUserId.Value))
                .ThenInclude(b => b.MediaImages)
            .OrderBy(c => c.Name)
            .ToListAsync();

        var filtered = userCollections.Where(c => c.MediaType == activeTab).ToList();

        ViewBag.ActiveTab = activeTab;
        ViewBag.ViewMode = string.IsNullOrWhiteSpace(viewMode) ? "SHELF" : viewMode;
        ViewBag.MovieCollectionCount = userCollections.Count(c => c.MediaType == "MOVIE");
        ViewBag.BookCollectionCount = userCollections.Count(c => c.MediaType == "BOOK");

        return View(filtered);
    }

    // Kullanıcı için aynı türde mükerrer isim kontrolü yaparak yeni koleksiyon oluşturur
    [HttpPost]
    public async Task<IActionResult> Create(string name, string mediaType)
    {
        var currentUserId = GetCurrentUserId();
        if (!currentUserId.HasValue) return Json(new { success = false, message = "Oturum doğrulanamadı." });

        if (string.IsNullOrWhiteSpace(name) || (mediaType != "MOVIE" && mediaType != "BOOK"))
        {
            return Json(new { success = false, message = "Koleksiyon adı ve türü zorunludur." });
        }

        var trimmedName = name.Trim();
        bool exists = await _context.Categories.AnyAsync(c =>
            c.UserId == currentUserId.Value &&
            c.MediaType == mediaType &&
            c.Name.ToLower() == trimmedName.ToLower());

        if (exists)
        {
            return Json(new { success = false, message = "Bu isimde bir koleksiyonunuz zaten mevcut." });
        }

        _context.Categories.Add(new Category
        {
            UserId = currentUserId.Value,
            Name = trimmedName,
            MediaType = mediaType
        });

        await _context.SaveChangesAsync();
        return Json(new { success = true, message = "Koleksiyon oluşturuldu." });
    }

    // Kullanıcının yalnızca kendisine ait koleksiyonun adını veya türünü günceller
    [HttpPost]
    public async Task<IActionResult> Edit(int id, string name, string mediaType)
    {
        var currentUserId = GetCurrentUserId();
        var category = await _context.Categories.FirstOrDefaultAsync(c => c.Id == id && c.UserId == currentUserId);
        if (category == null)
        {
            return Json(new { success = false, message = "Koleksiyon bulunamadı." });
        }

        if (string.IsNullOrWhiteSpace(name) || (mediaType != "MOVIE" && mediaType != "BOOK"))
        {
            return Json(new { success = false, message = "Geçersiz koleksiyon bilgisi." });
        }

        var trimmedName = name.Trim();
        bool duplicate = await _context.Categories.AnyAsync(c =>
            c.Id != id && c.UserId == currentUserId && c.MediaType == mediaType && c.Name.ToLower() == trimmedName.ToLower());

        if (duplicate)
        {
            return Json(new { success = false, message = "Bu isimde başka bir koleksiyonunuz zaten var." });
        }

        category.Name = trimmedName;
        category.MediaType = mediaType;

        await _context.SaveChangesAsync();
        return Json(new { success = true, message = "Koleksiyon güncellendi." });
    }

    // Koleksiyonu siler ancak içindeki film/kitap kayıtlarını korur (CategoryId = null yapılır)
    [HttpPost]
    public async Task<IActionResult> Delete(int id)
    {
        var currentUserId = GetCurrentUserId();
        var category = await _context.Categories
            .Include(c => c.Movies)
            .Include(c => c.Books)
            .FirstOrDefaultAsync(c => c.Id == id && c.UserId == currentUserId);

        if (category == null)
        {
            return Json(new { success = false, message = "Koleksiyon bulunamadı." });
        }

        // İş Kuralı: Koleksiyon silindiğinde arşivdeki eserler silinmez, yalnızca koleksiyon bağı kaldırılır
        foreach (var movie in category.Movies) movie.CategoryId = null;
        foreach (var book in category.Books) book.CategoryId = null;

        _context.Categories.Remove(category);
        await _context.SaveChangesAsync();

        return Json(new { success = true, message = "Koleksiyon silindi." });
    }
}