/*
 * Dosya Adı: Controllers/AnalyticsController.cs
 * Açıklama: Yalnızca Yönetici (Admin) ve Editör (Editor) rollerinin erişebildiği sistem
 *           analizi ve öneri havuzu kürasyon paneli denetleyicisidir. Yönetici için kullanıcı/oturum
 *           istatistiklerini ve gizlilik korumalı toplam arşiv sayılarını; Editör için ise
 *           öneri havuzu katkı ve eksik afiş takip verilerini hazırlar.
 */

using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MovieBookArchive.Models;

namespace MovieBookArchive.Controllers;

[Authorize(Roles = "Admin,Editor")]
public class AnalyticsController : Controller
{
    private readonly AppDbContext _context;

    public AnalyticsController(AppDbContext context)
    {
        _context = context;
    }

    // Aktif oturum çerezinden kullanıcının veritabanı ID'sini okur
    private int? GetCurrentUserId()
    {
        var claimVal = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        return int.TryParse(claimVal, out int userId) ? userId : null;
    }

    // Kullanıcının rolüne göre (Yönetici veya Editör) sistem metriklerini ve havuz dağılımını yükler
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var currentUserId = GetCurrentUserId();
        var userCountry = User.FindFirst("UserCountry")?.Value ?? "Türkiye (TR)";
        var refMovies = await _context.ReferenceMovies.ToListAsync();

        // Ortak film öneri havuzu genel ve kategori bazlı dağılım istatistikleri
        ViewBag.RefMovieTotal = refMovies.Count;
        ViewBag.RefMovieWithPoster = refMovies.Count(r => !string.IsNullOrEmpty(r.CoverImage));
        ViewBag.RefMovieMissingPoster = refMovies.Count(r => string.IsNullOrEmpty(r.CoverImage));
        ViewBag.RefMovieLocal = refMovies.Count(r => r.PageCode != "A" && r.Country != null && r.Country.Contains(userCountry));
        ViewBag.RefMovieForeign = refMovies.Count(r => r.PageCode != "A" && (r.Country == null || !r.Country.Contains(userCountry)));
        ViewBag.RefMovieAnimation = refMovies.Count(r => r.PageCode == "A");
        ViewBag.RecentRefMovies = refMovies.OrderByDescending(r => r.Id).Take(6).ToList();

        // Yönetici (Admin) Görünümü: Rol dağılımları, giriş logları ve içerik detayı açılmadan toplam arşiv sayıları
        if (User.IsInRole("Admin"))
        {
            var users = await _context.Users.Include(u => u.Role).ToListAsync();
            var todayStart = DateTime.Today;
            var sevenDaysAgo = DateTime.Today.AddDays(-7);

            ViewBag.TotalUsers = users.Count;
            ViewBag.ActiveUsers = users.Count(u => u.IsActive == 1);
            ViewBag.AdminCount = users.Count(u => u.Role.RoleName == "Admin");
            ViewBag.EditorCount = users.Count(u => u.Role.RoleName == "Editor");
            ViewBag.MemberCount = users.Count(u => u.Role.RoleName == "Member");

            ViewBag.TodayLogins = await _context.LoginLogs.CountAsync(l => l.LoginAt >= todayStart);
            ViewBag.WeeklyLogins = await _context.LoginLogs.CountAsync(l => l.LoginAt >= sevenDaysAgo);
            ViewBag.RecentLogins = await _context.LoginLogs
                .Include(l => l.User)
                .ThenInclude(u => u.Role)
                .OrderByDescending(l => l.Id)
                .Take(8)
                .ToListAsync();

            ViewBag.TotalPrivateMovies = await _context.Movies.CountAsync();
            ViewBag.TotalPrivateBooks = await _context.Books.CountAsync();
            return View();
        }

        // Editör Görünümü: Kendi öneri havuzu katkıları ve afişi eksik yapımlar listesi
        ViewBag.MyRefContributions = currentUserId.HasValue
            ? refMovies.Count(r => r.CreatedByUserId == currentUserId.Value)
            : 0;
        ViewBag.MissingPosterMovies = refMovies
            .Where(r => string.IsNullOrEmpty(r.CoverImage))
            .OrderByDescending(r => r.Id)
            .Take(6)
            .ToList();

        return View();
    }
}