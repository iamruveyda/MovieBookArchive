/*
 * Dosya Adı: Models/Category.cs
 * Açıklama: Her kullanıcının kendi kişisel film (MOVIE) veya kitap (BOOK) arşivini
 *           gruplamak için oluşturduğu özel raf ve koleksiyonları temsil eder.
 */

using System;
using System.Collections.Generic;

namespace MovieBookArchive.Models;

public partial class Category
{
    public int Id { get; set; }

    public string Name { get; set; } = null!;

    // Koleksiyon türü: "MOVIE" veya "BOOK"
    public string MediaType { get; set; } = null!;

    public int? UserId { get; set; }

    public virtual ICollection<Book> Books { get; set; } = new List<Book>();

    public virtual ICollection<Movie> Movies { get; set; } = new List<Movie>();

    public virtual User? User { get; set; }
}