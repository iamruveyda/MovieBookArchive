/*
 * Dosya Adı: Services/FileUploadService.cs
 * Açıklama: Kullanıcıların yüklediği film afişi ve kitap kapağı dosyalarını doğrular,
 *           SkiaSharp kütüphanesiyle en-boy oranını bozmadan yeniden boyutlandırır,
 *           WebP formatında sıkıştırır ve veritabanında taşınabilir şekilde saklanabilmesi
 *           için Base64 metin formatına (Data URI) dönüştürür.
 */

using SkiaSharp;

namespace MovieBookArchive.Services;

public class FileUploadService : IFileUploadService
{
    // Güvenlik amacıyla yalnızca izin verilen resim uzantılarını tutan liste (Büyük/küçük harf duyarsız)
    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".webp"
    };

    // Tekil görseli maksimum 650x1000 px sınırına ölçekler, WebP (85 kalite) olarak kodlar ve Base64 döndürür
    public async Task<string?> SaveImageAsync(IFormFile? file, string? fallbackUrl, string prefix)
    {
        if (file != null && file.Length > 0)
        {
            // Dosya uzantısı güvenlik kontrolü
            var extension = Path.GetExtension(file.FileName);
            if (!AllowedExtensions.Contains(extension))
            {
                return null;
            }

            // Yüklenen dosyayı bellek akışından okuyup SkiaSharp bitmap nesnesine çözümler
            using var inputStream = file.OpenReadStream();
            using var original = SKBitmap.Decode(inputStream);
            if (original == null) return null;

            int targetWidth = original.Width;
            int targetHeight = original.Height;

            // Görsel 650x1000 pikselden büyükse en-boy oranını koruyarak küçültme oranını hesaplar
            if (targetWidth > 650 || targetHeight > 1000)
            {
                double ratio = Math.Min(650.0 / targetWidth, 1000.0 / targetHeight);
                targetWidth = (int)(targetWidth * ratio);
                targetHeight = (int)(targetHeight * ratio);
            }

            // Görseli hedef boyutlara yeniden ölçekler ve %85 kalitede WebP formatında sıkıştırır
            using var resized = original.Resize(
                new SKImageInfo(targetWidth, targetHeight),
                new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
            using var image = SKImage.FromBitmap(resized ?? original);
            using var data = image.Encode(SKEncodedImageFormat.Webp, 85);

            // Sıkıştırılmış ikili veriyi HTML <img> etiketinde doğrudan kullanılabilecek Base64 Data URI'ye çevirir
            var base64String = Convert.ToBase64String(data.ToArray());
            return $"data:image/webp;base64,{base64String}";
        }

        // Dosya yüklenmemişse varsa harici görsel bağlantısını (URL) döndürür
        return string.IsNullOrWhiteSpace(fallbackUrl) ? null : fallbackUrl.Trim();
    }

    // Çoklu dosya yüklemelerini ve satır satır girilen yedek URL'leri işleyip tekilleştirilmiş liste üretir
    public async Task<List<string>> SaveMultipleImagesAsync(List<IFormFile>? files, string? fallbackUrls, string prefix)
    {
        var encodedList = new List<string>();

        // Yüklenen her dosyayı tekil işleme metodundan geçirir
        if (files != null && files.Any())
        {
            foreach (var file in files)
            {
                var encoded = await SaveImageAsync(file, null, prefix);
                if (!string.IsNullOrEmpty(encoded))
                {
                    encodedList.Add(encoded);
                }
            }
        }

        // Metin kutusundan satır bazlı girilen harici görsel adreslerini ayrıştırıp listeye ekler
        if (!string.IsNullOrWhiteSpace(fallbackUrls))
        {
            var urls = fallbackUrls
                .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(u => u.Trim())
                .Where(u => !string.IsNullOrWhiteSpace(u));

            encodedList.AddRange(urls);
        }

        // Aynı görselin mükerrer kaydedilmesini önlemek için tekilleştirir
        return encodedList.Distinct().ToList();
    }
}