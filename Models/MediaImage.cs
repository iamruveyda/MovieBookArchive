/*
 * Dosya Adı: Models/MediaImage.cs
 * Açıklama: Filmlere ve kitaplara ait çoklu afiş/kapak galerisi görsellerini
 *           (WebP/Base64 veri yolu ve ana kapak işaretçisiyle) saklayan varlık sınıfıdır.
 */

using System;
using System.Collections.Generic;

namespace MovieBookArchive.Models;

public partial class MediaImage
{
    public int Id { get; set; }

    // Görselin ait olduğu medya türü: "MOVIE" veya "BOOK"
    public string MediaType { get; set; } = null!;

    public int? MovieId { get; set; }

    public int? BookId { get; set; }

    public string ImagePath { get; set; } = null!;

    // Ana kapak durumu: 1 = Ana Kapak, 0 = Galeri Görseli
    public int IsPrimary { get; set; }

    public virtual Book? Book { get; set; }

    public virtual Movie? Movie { get; set; }
}