/*
 * Dosya Adı: Program.cs
 * Açıklama: Uygulamanın başlangıç (entry point) noktasıdır. Servis kayıtlarını
 *           (Dependency Injection), SQLite veritabanı bağlantısını, çerez tabanlı
 *           kimlik doğrulama ayarlarını ve HTTP istek hattını (Middleware Pipeline) yapılandırır.
 */

using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using MovieBookArchive.Models;
using MovieBookArchive.Services;

// Web uygulaması oluşturucusunu (Builder) ve yapılandırma ayarlarını başlatır
var builder = WebApplication.CreateBuilder(args);

// MVC mimarisi için Controller ve Razor View desteğini servis havuzuna ekler
builder.Services.AddControllersWithViews();

// Entity Framework Core aracılığıyla SQLite veritabanı bağlamını (AppDbContext) kaydeder
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("DefaultConnection")));

// Dosya/görsel yükleme servisini istek yaşam döngüsüne (Scoped) ekler
builder.Services.AddScoped<IFileUploadService, FileUploadService>();

// Çerez (Cookie) tabanlı kimlik doğrulama şemasını ve oturum sürelerini yapılandırır
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Auth/Login";
        options.AccessDeniedPath = "/Auth/AccessDenied";
        options.ExpireTimeSpan = TimeSpan.FromHours(4);
    });

// Yapılandırılan servislerle web uygulaması örneğini inşa eder
var app = builder.Build();

// Geliştirme (Development) ortamı dışındaysa genel hata yakalama sayfasını ve HSTS güvenliğini etkinleştirir
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

// HTTP isteklerini HTTPS'e yönlendirir, statik dosyaları sunar ve rota eşleştirmesini başlatır
app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();

// Kimlik doğrulama ve yetkilendirme katmanlarını sırayla çalıştırır
app.UseAuthentication();
app.UseAuthorization();

// Varsayılan MVC rota şablonunu tanımlar
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

// Uygulamayı başlatır ve gelen HTTP isteklerini dinlemeye başlar
app.Run();