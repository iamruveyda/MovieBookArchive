/*
 * Dosya Adı: Controllers/UserController.cs
 * Açıklama: Yalnızca Admin (Yönetici) rolüne sahip kullanıcıların erişebildiği ekip ve üye
 *           yönetim denetleyicisidir. Yeni hesap oluşturma, rol atama, parola sıfırlama,
 *           hesap aktif/pasif durumu değiştirme ve kullanıcı silme işlemlerini yürütür.
 */

using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MovieBookArchive.Helpers;
using MovieBookArchive.Models;

namespace MovieBookArchive.Controllers;

[Authorize(Roles = "Admin")]
public class UserController : Controller
{
    private readonly AppDbContext _context;

    public UserController(AppDbContext context)
    {
        _context = context;
    }

    // Yönetim ekibini (Yönetici/Editör) ve kayıtlı üyeleri son kayıt sırasına göre listeler
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var users = await _context.Users
            .Include(u => u.Role)
            .OrderByDescending(u => u.CreatedAt)
            .ThenByDescending(u => u.Id)
            .ToListAsync();

        ViewBag.Roles = await _context.Roles.OrderBy(r => r.Id).ToListAsync();
        ViewBag.Countries = await _context.Countries.OrderBy(c => c.Name).ToListAsync();
        ViewBag.ActiveAdminCount = users.Count(u => u.Role.RoleName == "Admin" && u.IsActive == 1);
        return View(users);
    }

    // Yönetici yetkisiyle seçilen rolde yeni kullanıcı hesabı oluşturur
    [HttpPost]
    public async Task<IActionResult> Create(string username, string email, string? country, string password, int roleId)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
            {
                return Json(new { success = false, message = "Kullanıcı adı, e-posta ve parola alanları zorunludur." });
            }

            if (!SecurityHelper.IsStrongPassword(password, out var pwdError))
            {
                return Json(new { success = false, message = pwdError });
            }

            bool exists = await _context.Users.AnyAsync(u => u.Username == username.Trim() || u.Email == email.Trim());
            if (exists)
            {
                return Json(new { success = false, message = "Bu kullanıcı adı veya e-posta adresi zaten kullanılıyor." });
            }

            var role = await _context.Roles.FindAsync(roleId);
            if (role == null)
            {
                return Json(new { success = false, message = "Seçilen rol geçersiz." });
            }

            var newUser = new User
            {
                Username = username.Trim(),
                DisplayName = username.Trim(),
                Email = email.Trim(),
                Country = string.IsNullOrWhiteSpace(country) ? "Türkiye (TR)" : country.Trim(),
                PasswordHash = SecurityHelper.ComputeSha256Hash(password),
                RoleId = role.Id,
                IsActive = 1,
                CreatedAt = DateTime.Now
            };

            _context.Users.Add(newUser);
            await _context.SaveChangesAsync();

            return Json(new { success = true, message = $"{newUser.Username} hesabı oluşturuldu." });
        }
        catch (Exception ex)
        {
            var detail = ex.InnerException?.Message ?? ex.Message;
            return Json(new { success = false, message = $"Kayıt hatası: {detail}" });
        }
    }

    // Kullanıcının sistem rolünü (Yönetici, Editör, Kullanıcı) günceller
    [HttpPost]
    public async Task<IActionResult> ChangeRole(int userId, int roleId)
    {
        var user = await _context.Users.Include(u => u.Role).FirstOrDefaultAsync(u => u.Id == userId);
        if (user == null)
        {
            return Json(new { success = false, message = "Kullanıcı bulunamadı." });
        }

        var targetRole = await _context.Roles.FindAsync(roleId);
        if (targetRole == null)
        {
            return Json(new { success = false, message = "Hedef rol bulunamadı." });
        }

        var currentUserIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        bool isSelf = currentUserIdClaim == user.Id.ToString();

        // İş Kuralı: Sistemde yalnızca 1 aktif yönetici varsa kendi rolünü düşürmesi engellenir
        if (isSelf && user.Role.RoleName == "Admin" && targetRole.RoleName != "Admin")
        {
            int activeAdminCount = await _context.Users
                .Include(u => u.Role)
                .CountAsync(u => u.Role.RoleName == "Admin" && u.IsActive == 1);

            if (activeAdminCount <= 1)
            {
                return Json(new { success = false, message = "Sistemdeki tek aktif yönetici olduğunuz için kendi rolünüzü değiştiremezsiniz." });
            }
        }

        user.RoleId = targetRole.Id;
        await _context.SaveChangesAsync();

        string trRoleName = targetRole.RoleName switch
        {
            "Admin" => "Yönetici",
            "Editor" => "Editör",
            "Member" => "Kullanıcı",
            _ => targetRole.RoleName
        };

        return Json(new { success = true, message = $"{user.Username} kullanıcısının rolü '{trRoleName}' olarak güncellendi." });
    }

    // Kullanıcı parolasını güvenlik politikasına uygun yeni bir parolayla sıfırlar
    [HttpPost]
    public async Task<IActionResult> ResetPassword(int userId, string newPassword)
    {
        var user = await _context.Users.FindAsync(userId);
        if (user == null)
        {
            return Json(new { success = false, message = "Kullanıcı bulunamadı." });
        }

        if (!SecurityHelper.IsStrongPassword(newPassword, out var pwdError))
        {
            return Json(new { success = false, message = pwdError });
        }

        user.PasswordHash = SecurityHelper.ComputeSha256Hash(newPassword);
        await _context.SaveChangesAsync();

        return Json(new { success = true, message = $"{user.Username} kullanıcısının parolası sıfırlandı." });
    }

    // Kullanıcı hesabını aktif veya pasif duruma geçirir (Yönetici kendini pasife alamaz)
    [HttpPost]
    public async Task<IActionResult> ToggleActive(int userId)
    {
        var user = await _context.Users.Include(u => u.Role).FirstOrDefaultAsync(u => u.Id == userId);
        if (user == null)
        {
            return Json(new { success = false, message = "Kullanıcı bulunamadı." });
        }

        var currentUserIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (currentUserIdClaim == user.Id.ToString())
        {
            return Json(new { success = false, message = "Kendi yönetici hesabınızı pasife alamazsınız." });
        }

        user.IsActive = user.IsActive == 1 ? 0 : 1;
        await _context.SaveChangesAsync();

        string stateText = user.IsActive == 1 ? "aktifleştirildi" : "pasife alındı";
        return Json(new { success = true, message = $"{user.Username} hesabı {stateText}." });
    }

    // Kullanıcıyı, kişisel arşiv kayıtlarını ve öneri havuzuna eklediği içerikleri siler
    [HttpPost]
    public async Task<IActionResult> Delete(int userId)
    {
        var user = await _context.Users.FindAsync(userId);
        if (user == null)
        {
            return Json(new { success = false, message = "Kullanıcı bulunamadı." });
        }

        var currentUserIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (currentUserIdClaim == user.Id.ToString())
        {
            return Json(new { success = false, message = "Aktif oturum açtığınız kendi yönetici hesabınızı silemezsiniz." });
        }

        // Kullanıcının kişisel film arşivini ve bağlı galeri görsellerini temizler
        var userMovies = await _context.Movies
            .Include(m => m.MediaImages)
            .Where(m => m.CreatedByUserId == user.Id)
            .ToListAsync();

        foreach (var movie in userMovies)
        {
            _context.MediaImages.RemoveRange(movie.MediaImages);
        }
        _context.Movies.RemoveRange(userMovies);

        // Kullanıcının kişisel kitap arşivini ve bağlı kapak görsellerini temizler
        var userBooks = await _context.Books
            .Include(b => b.MediaImages)
            .Where(b => b.CreatedByUserId == user.Id)
            .ToListAsync();

        foreach (var book in userBooks)
        {
            _context.MediaImages.RemoveRange(book.MediaImages);
        }
        _context.Books.RemoveRange(userBooks);

        // Kullanıcının ortak öneri havuzuna eklediği kayıtları temizler
        var refMovies = await _context.ReferenceMovies.Where(r => r.CreatedByUserId == user.Id).ToListAsync();
        _context.ReferenceMovies.RemoveRange(refMovies);

        var refBooks = await _context.ReferenceBooks.Where(r => r.CreatedByUserId == user.Id).ToListAsync();
        _context.ReferenceBooks.RemoveRange(refBooks);

        _context.Users.Remove(user);
        await _context.SaveChangesAsync();

        return Json(new { success = true, message = $"{user.Username} kullanıcısı ve eklediği tüm kayıtlar sistemden silindi." });
    }
}