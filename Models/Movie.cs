/*
 * Dosya Adı: Models/Movie.cs
 * Açıklama: Kullanıcının kişisel film arşivindeki yapımların künye bilgilerini,
 *           uyarlama detaylarını, izleme ajandası notlarını (yer, tarih, replik,
 *           kişisel etiketler) ve 8 kriterli puanlama sonuçlarını tutan varlık sınıfıdır.
 */

using System;
using System.Collections.Generic;

namespace MovieBookArchive.Models;

public partial class Movie
{
    public int Id { get; set; }

    // Arşiv sayfa kodu: TR (Yerli), Y (Yabancı), A (Animasyon)
    public string PageCode { get; set; } = null!;

    public int? SeriesNo { get; set; }

    public int? ReleaseYear { get; set; }

    public string OriginalTitle { get; set; } = null!;

    public string? LocalTitle { get; set; }

    public string? SeriesName { get; set; }

    public string? ProductionCompany { get; set; }

    public string? MovieGenre { get; set; }

    public string? Country { get; set; }

    public string? ProductionType { get; set; }

    // Uyarlama durumu ve kaynak kitap bilgileri
    public string? AdaptationType { get; set; }

    public string? AdaptedBookTitle { get; set; }

    public string? AdaptedBookType { get; set; }

    public string? AdaptedBookAuthor { get; set; }

    public int? AdaptedBookId { get; set; }

    public int? CategoryId { get; set; }

    public string? CoverImage { get; set; }

    public int? CreatedByUserId { get; set; }

    // Kişisel izleme ajandası ve not alanları
    public string? WatchStatus { get; set; }

    public string? WatchedDate { get; set; }

    public int? Rating { get; set; }

    public string? FavoriteCharacter { get; set; }

    public string? MemorableQuote { get; set; }

    public string? RecommendTo { get; set; }

    public string? PersonalReview { get; set; }

    public DateTime? CreatedAt { get; set; }

    public string? WatchedPlace { get; set; }

    public string? LocationAddress { get; set; }

    public string? WatchedWith { get; set; }

    public string? MoodTags { get; set; }

    public string? PersonalTags { get; set; }

    // 8 değerlendirme ölçütü (0.5 - 5.0) ve ağırlıklı ortalama puan
    public double? ScoreStory { get; set; }

    public double? ScoreActing { get; set; }

    public double? ScoreDirecting { get; set; }

    public double? ScoreCinematography { get; set; }

    public double? ScoreMusic { get; set; }

    public double? ScoreEditing { get; set; }

    public double? ScoreDialogue { get; set; }

    public double? ScoreEmotion { get; set; }

    public double? OverallRating { get; set; }

    public string? ShortSummary { get; set; }

    // İlişkili varlıklar (Navigation Properties)
    public virtual Book? AdaptedBook { get; set; }

    public virtual Category? Category { get; set; }

    public virtual User? CreatedByUser { get; set; }

    public virtual ICollection<MediaImage> MediaImages { get; set; } = new List<MediaImage>();
}