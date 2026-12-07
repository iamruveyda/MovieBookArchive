/*
 * Dosya Adı: Models/ErrorViewModel.cs
 * Açıklama: Uygulama genelinde yakalanan istisnalar (Exceptions) için hata sayfasına
 *           aktarılan benzersiz istek izleme kimliğini (RequestId) taşıyan görünüm modelidir.
 */

namespace MovieBookArchive.Models
{
    public class ErrorViewModel
    {
        // HTTP isteğine ait benzersiz izleme kimliği
        public string? RequestId { get; set; }

        // İstek kimliği boş değilse hata ekranında gösterilip gösterilmeyeceğini belirler
        public bool ShowRequestId => !string.IsNullOrEmpty(RequestId);
    }
}