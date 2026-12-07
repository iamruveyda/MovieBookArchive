/*
- Dosya Adı: Services/IFileUploadService.cs
- Açıklama: Tekli ve çoklu medya görsellerinin (afiş ve kapak dosyaları)
-           doğrulanması, işlenmesi ve veritabanında saklanabilir formata
-           dönüştürülmesi için bağımlılık enjeksiyonu (Dependency Injection)
-           sözleşmesini tanımlayan servis arayüzüdür.
 */

namespace MovieBookArchive.Services;

public interface IFileUploadService
{
    // Tekil görsel dosyasını veya yedek adres bilgisini işleyerek saklanabilir formatta döndürür
    Task<string?> SaveImageAsync(IFormFile? file, string? fallbackUrl, string prefix);

    // Çoklu görsel dosyalarını ve alternatif adresleri işleyerek geçerli görsel listesi döndürür
    Task<List<string>> SaveMultipleImagesAsync(List<IFormFile>? files, string? fallbackUrls, string prefix);
}