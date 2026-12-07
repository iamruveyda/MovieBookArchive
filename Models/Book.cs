/*
 * Dosya Adı: Models/Book.cs
 * Açıklama: Kullanıcının kişisel kitap arşivindeki eserlerin künye ve baskı bilgilerini,
 *           hedef kitle kodunu (Y/G/Ç), okuma ajandası notlarını (alıntılar, etiketler,
 *           bitirme tarihi) ve 8 kriterli puanlama sonuçlarını tutan varlık sınıfıdır.
 */

using System;
using System.Collections.Generic;

namespace MovieBookArchive.Models;

public partial class Book
{
    public int Id { get; set; }

    public string? SeriesCode { get; set; }

    public string? Genre { get; set; }

    public string Title { get; set; } = null!;

    public string? OriginalTitle { get; set; }

    public string? SeriesName { get; set; }

    public string? Publisher { get; set; }

    public string? EditionDate { get; set; }

    public int? PageCount { get; set; }

    public string? Translator { get; set; }

    public string? EditorName { get; set; }

    public string? Illustrator { get; set; }

    public string? Language { get; set; }

    public int? CategoryId { get; set; }

    public string? CoverImage { get; set; }

    // Hedef kitle kodu: Y (Genel Okur), G (Gençlik), Ç (Çocuk)
    public string? TargetAudience { get; set; }

    public int? CreatedByUserId { get; set; }

    public int? SeriesNo { get; set; }

    public string? AuthorName { get; set; }

    // Kişisel okuma ajandası ve not alanları
    public string? ReadStatus { get; set; }

    public string? ReadDate { get; set; }

    public int? Rating { get; set; }

    public string? FavoriteCharacter { get; set; }

    public string? MemorableQuote { get; set; }

    public string? RecommendTo { get; set; }

    public string? PersonalReview { get; set; }

    public string? CreatedAt { get; set; }

    public string? MoodTags { get; set; }

    public string? PersonalTags { get; set; }

    public string? ShortSummary { get; set; }

    // 8 değerlendirme ölçütü (0.5 - 5.0) ve ağırlıklı ortalama puan
    public double? ScorePlot { get; set; }

    public double? ScoreCharacters { get; set; }

    public double? ScoreStyle { get; set; }

    public double? ScoreAtmosphere { get; set; }

    public double? ScorePacing { get; set; }

    public double? ScoreDialogue { get; set; }

    public double? ScoreEmotion { get; set; }

    public double? ScoreTranslation { get; set; }

    public double? OverallRating { get; set; }

    // İlişkili varlıklar (Navigation Properties)
    public virtual ICollection<BookAuthor> BookAuthors { get; set; } = new List<BookAuthor>();

    public virtual Category? Category { get; set; }

    public virtual User? CreatedByUser { get; set; }

    public virtual ICollection<MediaImage> MediaImages { get; set; } = new List<MediaImage>();

    public virtual ICollection<Movie> Movies { get; set; } = new List<Movie>();
}