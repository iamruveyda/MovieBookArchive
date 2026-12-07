/*
 * Dosya Adı: Helpers/SecurityHelper.cs
 * Açıklama: Parola SHA-256 özetleme (hashing) ve güçlü parola politikası doğrulama
 *           kurallarını Auth, Account ve User denetleyicileri için tek merkezde toplar.
 */

using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace MovieBookArchive.Helpers;

public static class SecurityHelper
{
    // Düz metin parolayı veritabanında güvenli saklamak için geri döndürülemez SHA-256 özetine çevirir
    public static string ComputeSha256Hash(string rawData)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawData));
        var builder = new StringBuilder();
        foreach (var b in bytes)
        {
            builder.Append(b.ToString("x2"));
        }
        return builder.ToString();
    }

    // Parolanın en az 8 karakter, büyük/küçük harf, rakam ve özel karakter içerdiğini doğrular
    public static bool IsStrongPassword(string password, out string errorMessage)
    {
        if (string.IsNullOrWhiteSpace(password) || password.Length < 8)
        {
            errorMessage = "Parola en az 8 karakter uzunluğunda olmalıdır.";
            return false;
        }
        if (!Regex.IsMatch(password, "[A-Z]"))
        {
            errorMessage = "Parola en az bir büyük harf (A-Z) içermelidir.";
            return false;
        }
        if (!Regex.IsMatch(password, "[a-z]"))
        {
            errorMessage = "Parola en az bir küçük harf (a-z) içermelidir.";
            return false;
        }
        if (!Regex.IsMatch(password, "[0-9]"))
        {
            errorMessage = "Parola en az bir rakam (0-9) içermelidir.";
            return false;
        }
        if (!Regex.IsMatch(password, "[^a-zA-Z0-9]"))
        {
            errorMessage = "Parola en az bir özel karakter (!, @, #, *, ? vb.) içermelidir.";
            return false;
        }

        errorMessage = string.Empty;
        return true;
    }
}