/*
 * Dosya Adı: Controllers/AuthController.cs
 * Açıklama: Kullanıcı oturum açma (Login), yeni üyelik kaydı (Register), çıkış (Logout)
 *           ve yetkisiz erişim (AccessDenied) süreçlerini yöneten kimlik doğrulama denetleyicisidir.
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

public class AuthController : Controller
{
    private readonly AppDbContext _context;

    public AuthController(AppDbContext context)
    {
        _context = context;
    }

    // Doğrulanan kullanıcı bilgilerini (ID, Ad, E-posta, Rol, Ülke) Claim olarak oturum çerezine yazar
    private async Task SignInUserAsync(User user)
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

    // Oturum açma sayfasını görüntüler (Zaten giriş yapılmışsa ana sayfaya yönlendirir)
    [HttpGet]
    [AllowAnonymous]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity != null && User.Identity.IsAuthenticated)
        {
            return RedirectToAction("Index", "Home");
        }

        ViewData["ReturnUrl"] = returnUrl;
        return View();
    }

    // Kullanıcı adı/e-posta ve parola kontrolü yaparak oturum açar, giriş geçmişini (LoginLog) kaydeder
    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(string usernameOrEmail, string password, string? returnUrl = null)
    {
        if (string.IsNullOrWhiteSpace(usernameOrEmail) || string.IsNullOrWhiteSpace(password))
        {
            ViewBag.Error = "Kullanıcı adı/e-posta ve parola alanları zorunludur.";
            return View();
        }

        var passwordHash = SecurityHelper.ComputeSha256Hash(password);

        // Yalnızca aktif (IsActive == 1) ve parolası eşleşen kullanıcının girişine izin verilir
        var user = await _context.Users
            .Include(u => u.Role)
            .FirstOrDefaultAsync(u =>
                (u.Username == usernameOrEmail || u.Email == usernameOrEmail) &&
                u.PasswordHash == passwordHash &&
                u.IsActive == 1);

        if (user == null)
        {
            ViewBag.Error = "Geçersiz kullanıcı bilgisi veya pasif hesap.";
            return View();
        }

        await SignInUserAsync(user);

        // Analiz ekranındaki aktif kullanım istatistikleri için giriş zamanını loglar
        _context.LoginLogs.Add(new LoginLog
        {
            UserId = user.Id,
            LoginAt = DateTime.Now
        });
        await _context.SaveChangesAsync();

        // Url.IsLocalUrl kontrolü ile dış site yönlendirme (Open Redirect) saldırılarını engeller
        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
        {
            return Redirect(returnUrl);
        }

        return RedirectToAction("Index", "Home");
    }

    // Yeni üyelik kayıt formunu ülke listesiyle birlikte açar
    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> Register()
    {
        if (User.Identity != null && User.Identity.IsAuthenticated)
        {
            return RedirectToAction("Index", "Home");
        }

        ViewBag.Countries = await _context.Countries.OrderBy(c => c.Name).ToListAsync();
        return View();
    }

    // Yeni kullanıcıyı varsayılan "Member" (Üye) rolüyle veritabanına kaydeder
    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(string username, string email, string country, string password, string confirmPassword)
    {
        ViewBag.Countries = await _context.Countries.OrderBy(c => c.Name).ToListAsync();

        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            ViewBag.Error = "Tüm alanların doldurulması zorunludur.";
            return View();
        }

        if (password != confirmPassword)
        {
            ViewBag.Error = "Girilen parolalar eşleşmiyor.";
            return View();
        }

        if (!SecurityHelper.IsStrongPassword(password, out var pwdError))
        {
            ViewBag.Error = pwdError;
            return View();
        }

        // Kullanıcı adı ve e-posta benzersizlik (Unique) kontrolü
        bool exists = await _context.Users.AnyAsync(u => u.Username == username.Trim() || u.Email == email.Trim());
        if (exists)
        {
            ViewBag.Error = "Bu kullanıcı adı veya e-posta adresi zaten kayıtlı.";
            return View();
        }

        var memberRole = await _context.Roles.FirstOrDefaultAsync(r => r.RoleName == "Member");
        if (memberRole == null)
        {
            ViewBag.Error = "Sistem rol tanımı bulunamadı.";
            return View();
        }

        var newUser = new User
        {
            Username = username.Trim(),
            DisplayName = username.Trim(),
            Email = email.Trim(),
            Country = string.IsNullOrWhiteSpace(country) ? "Türkiye (TR)" : country.Trim(),
            PasswordHash = SecurityHelper.ComputeSha256Hash(password),
            RoleId = memberRole.Id,
            IsActive = 1,
            CreatedAt = DateTime.Now
        };

        _context.Users.Add(newUser);
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = "Kaydınız oluşturuldu. Şimdi giriş yapabilirsiniz.";
        return RedirectToAction("Login");
    }

    // Oturum çerezini silerek güvenli çıkış yapar
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction("Index", "Home");
    }

    // Yetkisiz sayfa erişimlerinde gösterilen uyarı sayfasını açar
    [HttpGet]
    [AllowAnonymous]
    public IActionResult AccessDenied()
    {
        return View();
    }
}