/*
 * Dosya Adı: Models/User.cs
 * Açıklama: Sistemdeki kayıtlı kullanıcıların kimlik bilgilerini, profil tercihlerini,
 *           aktiflik durumunu ve kişisel arşiv/koleksiyon/log ilişkilerini temsil eden varlık sınıfıdır.
 */

using System;
using System.Collections.Generic;

namespace MovieBookArchive.Models;

public partial class User
{
    public int Id { get; set; }

    public string Username { get; set; } = null!;

    public string Email { get; set; } = null!;

    // Parolanın geri döndürülemez SHA-256 özet değeri
    public string PasswordHash { get; set; } = null!;

    public int RoleId { get; set; }

    // Hesap durumu: 1 = Aktif, 0 = Pasif
    public int IsActive { get; set; }

    public DateTime CreatedAt { get; set; }

    // Yerli/Yabancı yapım ayrımında referans alınan kullanıcı ülkesi
    public string? Country { get; set; }

    public string? DisplayName { get; set; }

    public string? BirthDate { get; set; }

    public string? Bio { get; set; }

    public string? LikedGenres { get; set; }

    public string? DislikedGenres { get; set; }

    // İlişkili koleksiyonlar (Navigation Properties)
    public virtual ICollection<Book> Books { get; set; } = new List<Book>();

    public virtual ICollection<Category> Categories { get; set; } = new List<Category>();

    public virtual ICollection<LoginLog> LoginLogs { get; set; } = new List<LoginLog>();

    public virtual ICollection<Movie> Movies { get; set; } = new List<Movie>();

    public virtual ICollection<ReferenceBook> ReferenceBooks { get; set; } = new List<ReferenceBook>();

    public virtual ICollection<ReferenceMovie> ReferenceMovies { get; set; } = new List<ReferenceMovie>();

    public virtual Role Role { get; set; } = null!;
}