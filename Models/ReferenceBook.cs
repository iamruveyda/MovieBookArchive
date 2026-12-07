/*
 * Dosya Adı: Models/ReferenceBook.cs
 * Açıklama: Yönetici ve Editörlerin oluşturduğu ortak kitap öneri havuzu kayıtlarını
 *           (kişisel okuma notlarından bağımsız katalog ve yayınevi baskı verilerini) tutar.
 */

using System;
using System.Collections.Generic;

namespace MovieBookArchive.Models;

public partial class ReferenceBook
{
    public int Id { get; set; }

    public string? TargetAudience { get; set; }

    public int? SeriesNo { get; set; }

    public string? BookGenre { get; set; }

    public string? AuthorName { get; set; }

    public string LocalTitle { get; set; } = null!;

    public string? OriginalTitle { get; set; }

    public string? SeriesName { get; set; }

    public string? Publisher { get; set; }

    public string? EditionInfo { get; set; }

    public int? PageCount { get; set; }

    public string? Translator { get; set; }

    public string? EditorName { get; set; }

    public string? Illustrator { get; set; }

    public string? Language { get; set; }

    public string? CoverImage { get; set; }

    public int? CreatedByUserId { get; set; }

    public virtual User? CreatedByUser { get; set; }
}