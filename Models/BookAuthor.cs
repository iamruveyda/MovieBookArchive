/*
 * Dosya Adı: Models/BookAuthor.cs
 * Açıklama: Çok yazarlı kitapları desteklemek amacıyla Book ve Author tabloları arasındaki
 *           çoktan-çoğa (M:N) bağlantıyı kuran ara tablo (Junction Entity) sınıfıdır.
 */

using System;
using System.Collections.Generic;

namespace MovieBookArchive.Models;

public partial class BookAuthor
{
    public int Id { get; set; }

    public int BookId { get; set; }

    public int AuthorId { get; set; }

    public virtual Author Author { get; set; } = null!;

    public virtual Book Book { get; set; } = null!;
}