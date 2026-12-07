/*
 * Dosya Adı: Controllers/AccountController.cs
 * Açıklama: Oturum açmış kullanıcının profil bilgilerini, sevdiği/sevmediği tür tercihlerini,
 *           parola değişikliğini ve hesap silme işlemlerini yöneten denetleyicidir.
 */

using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MovieBookArchive.Helpers;
using MovieBookArchive.Models;

namespace MovieBookArchive.Controllers;

[Authorize]
public class AccountController : Controller
{
    private readonly AppDbContext _context;

    public AccountController(AppDbContext context)
    {
        _context = context;
    }

    // Aktif oturum çerezinden kullanıcının veritabanı ID'sini okur
    private int? GetCurrentUserId()
    {
        var claimVal = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        return int.TryParse(claimVal, out int userId) ? userId : null;
    }

    // Profil veya ülke bilgisi güncellendiğinde oturum çerezindeki (Cookie) Claim verilerini yeniler
    private async Task RefreshUserCookieAsync(User user)
    {
        var userCountry = string.IsNullOrWhiteSpace(user.Country) ? "Türkiye (TR)" : user.Country;

        var claims = new List<Claim>
        {
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Name, user.Username),
            new Claim(ClaimTypes.Email, user.Email),
            new Claim(ClaimTypes.Role, user.Role.RoleName),
            new Claim("UserCountry", userCountry)
        };

        var claimsIdentity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(claimsIdentity),
            new AuthenticationProperties { IsPersistent = true });
    }

    // Kullanıcının rolüne göre (Admin/Editor veya Üye) özet istatistiklerle profil sayfasını açar
    [HttpGet]
    public async Task<IActionResult> Profile()
    {
        var currentUserId = GetCurrentUserId();
        if (!currentUserId.HasValue) return RedirectToAction("Login", "Auth");

        var user = await _context.Users
            .Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == currentUserId.Value);

        if (user == null) return RedirectToAction("Login", "Auth");

        ViewBag.Countries = await _context.Countries.OrderBy(c => c.Name).ToListAsync();

        bool isPrivileged = user.Role.RoleName == "Admin" || user.Role.RoleName == "Editor";
        if (isPrivileged)
        {
            ViewBag.RefMovieCount = await _context.ReferenceMovies.CountAsync();
            ViewBag.MyRefMovieCount = await _context.ReferenceMovies.CountAsync(r => r.CreatedByUserId == user.Id);
            ViewBag.TotalUserCount = await _context.Users.CountAsync();
            ViewBag.ActiveAdminCount = await _context.Users
                .Include(u => u.Role)
                .CountAsync(u => u.Role.RoleName == "Admin" && u.IsActive == 1);
        }
        else
        {
            ViewBag.MovieCount = await _context.Movies.CountAsync(m => m.CreatedByUserId == user.Id);
            ViewBag.BookCount = await _context.Books.CountAsync(b => b.CreatedByUserId == user.Id);
        }

        return View(user);
    }

    // Profil bilgilerini ve tür tercihlerini günceller (Bir tür aynı anda hem sevilen hem sevilmeyen olamaz)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateProfile(
        string? displayName,
        string email,
        string? birthDate,
        string country,
        string? bio,
        List<string>? likedGenres,
        List<string>? dislikedGenres)
    {
        var currentUserId = GetCurrentUserId();
        if (!currentUserId.HasValue) return RedirectToAction("Login", "Auth");

        var user = await _context.Users
            .Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == currentUserId.Value);

        if (user == null) return RedirectToAction("Login", "Auth");

        if (string.IsNullOrWhiteSpace(email))
        {
            TempData["ErrorMessage"] = "E-posta adresi boş bırakılamaz.";
            return RedirectToAction("Profile");
        }

        bool emailInUse = await _context.Users.AnyAsync(u => u.Id != user.Id && u.Email == email.Trim());
        if (emailInUse)
        {
            TempData["ErrorMessage"] = "Bu e-posta adresi başka bir hesap tarafından kullanılıyor.";
            return RedirectToAction("Profile");
        }

        // Çakışan türleri temizler: Sevilen listesinde olan bir tür sevilmeyen listesinden çıkarılır
        var cleanLiked = likedGenres?.Distinct().ToList() ?? new List<string>();
        var cleanDisliked = dislikedGenres?.Where(g => !cleanLiked.Contains(g)).Distinct().ToList() ?? new List<string>();

        user.DisplayName = string.IsNullOrWhiteSpace(displayName) ? user.Username : displayName.Trim();
        user.Email = email.Trim();
        user.BirthDate = string.IsNullOrWhiteSpace(birthDate) ? null : birthDate.Trim();
        user.Country = string.IsNullOrWhiteSpace(country) ? "Türkiye (TR)" : country.Trim();
        user.Bio = string.IsNullOrWhiteSpace(bio) ? null : bio.Trim();
        user.LikedGenres = cleanLiked.Any() ? string.Join(", ", cleanLiked) : null;
        user.DislikedGenres = cleanDisliked.Any() ? string.Join(", ", cleanDisliked) : null;

        await _context.SaveChangesAsync();
        await RefreshUserCookieAsync(user);

        TempData["SuccessMessage"] = "Hesap detaylarınız ve tür tercihleriniz güncellendi.";
        return RedirectToAction("Profile");
    }

    // Mevcut parolayı doğruladıktan sonra yeni parolayı SHA-256 ile özetleyip kaydeder
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangePassword(string currentPassword, string newPassword, string confirmNewPassword)
    {
        var currentUserId = GetCurrentUserId();
        if (!currentUserId.HasValue) return RedirectToAction("Login", "Auth");

        var user = await _context.Users.FindAsync(currentUserId.Value);
        if (user == null) return RedirectToAction("Login", "Auth");

        if (SecurityHelper.ComputeSha256Hash(currentPassword ?? string.Empty) != user.PasswordHash)
        {
            TempData["ErrorMessage"] = "Mevcut parolanız hatalı.";
            return RedirectToAction("Profile");
        }

        if (newPassword != confirmNewPassword)
        {
            TempData["ErrorMessage"] = "Yeni parolalar eşleşmiyor.";
            return RedirectToAction("Profile");
        }

        if (!SecurityHelper.IsStrongPassword(newPassword, out var pwdError))
        {
            TempData["ErrorMessage"] = pwdError;
            return RedirectToAction("Profile");
        }

        user.PasswordHash = SecurityHelper.ComputeSha256Hash(newPassword);
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = "Parolanız başarıyla değiştirildi.";
        return RedirectToAction("Profile");
    }

    // Kullanıcının hesabını ve tüm ilişkili arşiv/görsel kayıtlarını siler (Son aktif Admin silinemez)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteAccount(string confirmPassword)
    {
        var currentUserId = GetCurrentUserId();
        if (!currentUserId.HasValue) return RedirectToAction("Login", "Auth");

        var user = await _context.Users
            .Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == currentUserId.Value);

        if (user == null) return RedirectToAction("Login", "Auth");

        if (SecurityHelper.ComputeSha256Hash(confirmPassword ?? string.Empty) != user.PasswordHash)
        {
            TempData["ErrorMessage"] = "Hesabı silmek için mevcut parolanızı doğru girmelisiniz.";
            return RedirectToAction("Profile");
        }

        // İş Kuralı: Sistemin yöneticisiz kalmasını önlemek için tek aktif Admin hesabının silinmesi engellenir
        if (user.Role.RoleName == "Admin")
        {
            int activeAdminCount = await _context.Users
                .Include(u => u.Role)
                .CountAsync(u => u.Role.RoleName == "Admin" && u.IsActive == 1);

            if (activeAdminCount <= 1)
            {
                TempData["ErrorMessage"] = "Sistemdeki tek aktif yönetici hesabı silinemez.";
                return RedirectToAction("Profile");
            }
        }

        var userMovies = await _context.Movies
            .Include(m => m.MediaImages)
            .Where(m => m.CreatedByUserId == user.Id)
            .ToListAsync();

        foreach (var movie in userMovies)
        {
            _context.MediaImages.RemoveRange(movie.MediaImages);
        }
        _context.Movies.RemoveRange(userMovies);

        var userBooks = await _context.Books
            .Include(b => b.MediaImages)
            .Where(b => b.CreatedByUserId == user.Id)
            .ToListAsync();

        foreach (var book in userBooks)
        {
            _context.MediaImages.RemoveRange(book.MediaImages);
        }
        _context.Books.RemoveRange(userBooks);

        var refMovies = await _context.ReferenceMovies.Where(r => r.CreatedByUserId == user.Id).ToListAsync();
        _context.ReferenceMovies.RemoveRange(refMovies);

        var refBooks = await _context.ReferenceBooks.Where(r => r.CreatedByUserId == user.Id).ToListAsync();
        _context.ReferenceBooks.RemoveRange(refBooks);

        _context.Users.Remove(user);
        await _context.SaveChangesAsync();

        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        TempData["SuccessMessage"] = "Hesabınız ve kişisel kayıtlarınız kalıcı olarak silindi.";
        return RedirectToAction("Login", "Auth");
    }
}