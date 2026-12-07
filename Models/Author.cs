/*
 * Dosya Adı: Models/Author.cs
 * Açıklama: Kitap kayıtlarıyla çoktan-çoğa (M:N) ilişkilendirilen tekil yazar kayıtlarını
 *           ve yazarın bağlı olduğu eser ilişkilerini temsil eden varlık sınıfıdır.
 */

using System;
using System.Collections.Generic;

namespace MovieBookArchive.Models;

public partial class Author
{
    public int Id { get; set; }

    public string FullName { get; set; } = null!;

    public string? Country { get; set; }

    public virtual ICollection<BookAuthor> BookAuthors { get; set; } = new List<BookAuthor>();
}