/*
 * Dosya Adı: Models/ReferenceMovie.cs
 * Açıklama: Yönetici ve Editörlerin oluşturduğu ortak film öneri havuzu kayıtlarını
 *           (kişisel kullanıcı notlarından bağımsız katalog ve afiş verilerini) tutar.
 */

using System;
using System.Collections.Generic;

namespace MovieBookArchive.Models;

public partial class ReferenceMovie
{
    public int Id { get; set; }

    public string? PageCode { get; set; }

    public int? SeriesNo { get; set; }

    public int? ReleaseYear { get; set; }

    public string OriginalTitle { get; set; } = null!;

    public string? LocalTitle { get; set; }

    public string? SeriesName { get; set; }

    public string? ProductionCompany { get; set; }

    public string? MovieGenre { get; set; }

    public string? Country { get; set; }

    public string? ProductionType { get; set; }

    public string? AdaptationType { get; set; }

    public string? AdaptedBookTitle { get; set; }

    public string? AdaptedBookType { get; set; }

    public string? AdaptedBookAuthor { get; set; }

    public string? CoverImage { get; set; }

    public int? CreatedByUserId { get; set; }

    public virtual User? CreatedByUser { get; set; }
}