/*
 * Dosya Adı: Models/AppDbContext.cs
 * Açıklama: Entity Framework Core veritabanı bağlam (DbContext) sınıfıdır.
 *           C# model sınıfları ile SQLite veritabanı tabloları, sütun adları
 *           ve tablolar arası yabancı anahtar (Foreign Key) ilişkileri arasındaki
 *           eşleştirmeyi (Fluent API Mapping) yönetir.
 */

using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore;

namespace MovieBookArchive.Models;

public partial class AppDbContext : DbContext
{
    public AppDbContext()
    {
    }

    // Program.cs üzerinden Dependency Injection ile gelen SQLite bağlantı ayarlarını alır
    public AppDbContext(DbContextOptions<AppDbContext> options)
        : base(options)
    {
    }

    // Veritabanı tablolarını temsil eden DbSet koleksiyonları
    public virtual DbSet<Author> Authors { get; set; }                 // Yazarlar sözlüğü
    public virtual DbSet<Book> Books { get; set; }                     // Kullanıcıların kişisel kitap arşivi ve okuma ajandası
    public virtual DbSet<BookAuthor> BookAuthors { get; set; }         // Kitap - Yazar çoka-çok (M:N) ilişki tablosu
    public virtual DbSet<Category> Categories { get; set; }            // Kullanıcıya özel film/kitap koleksiyonları
    public virtual DbSet<Country> Countries { get; set; }              // Ülke adları ve ISO kodları sözlüğü
    public virtual DbSet<LoginLog> LoginLogs { get; set; }             // Sistem oturum açma geçmişi (Analiz paneli için)
    public virtual DbSet<MediaImage> MediaImages { get; set; }         // Film ve kitaplara ait çoklu afiş/kapak galerisi
    public virtual DbSet<Movie> Movies { get; set; }                   // Kullanıcıların kişisel film arşivi ve dijital ajandası
    public virtual DbSet<ReferenceBook> ReferenceBooks { get; set; }   // Ortak kitap öneri havuzu
    public virtual DbSet<ReferenceMovie> ReferenceMovies { get; set; } // Ortak film öneri havuzu
    public virtual DbSet<Role> Roles { get; set; }                     // Sistem yetki rolleri (Admin, Editor, Member)
    public virtual DbSet<User> Users { get; set; }                     // Kayıtlı kullanıcı hesapları ve tercihleri

    // Yalnızca dışarıdan (Program.cs üzerinden) yapılandırma verilmediğinde devreye giren yedek SQLite yolu
    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        if (!optionsBuilder.IsConfigured)
        {
            optionsBuilder.UseSqlite("Data Source=database/archive.db");
        }
    }
    // Tablo isimleri, sütun eşleştirmeleri, benzersiz indeksler ve silme davranışlarını tanımlar
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Yazarlar tablosu (Aynı yazar adının tekrar etmesini önleyen Unique Index içerir)
        modelBuilder.Entity<Author>(entity =>
        {
            entity.ToTable("authors");

            entity.HasIndex(e => e.FullName, "IX_authors_full_name").IsUnique();

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.Country).HasColumnName("country");
            entity.Property(e => e.FullName).HasColumnName("full_name");
        });

        // Kişisel kitap arşivi ve okuma ajandası tablosu
        modelBuilder.Entity<Book>(entity =>
        {
            entity.ToTable("books");

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.AuthorName).HasColumnName("author_name");
            entity.Property(e => e.CategoryId).HasColumnName("category_id");
            entity.Property(e => e.CoverImage).HasColumnName("cover_image");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at");
            entity.Property(e => e.CreatedByUserId).HasColumnName("created_by_user_id");
            entity.Property(e => e.EditionDate).HasColumnName("edition_date");
            entity.Property(e => e.EditorName).HasColumnName("editor_name");
            entity.Property(e => e.FavoriteCharacter).HasColumnName("favorite_character");
            entity.Property(e => e.Genre).HasColumnName("genre");
            entity.Property(e => e.Illustrator).HasColumnName("illustrator");
            entity.Property(e => e.Language).HasColumnName("language");
            entity.Property(e => e.MemorableQuote).HasColumnName("memorable_quote");
            entity.Property(e => e.MoodTags).HasColumnName("mood_tags");
            entity.Property(e => e.OriginalTitle).HasColumnName("original_title");
            entity.Property(e => e.OverallRating).HasColumnName("overall_rating");
            entity.Property(e => e.PageCount).HasColumnName("page_count");
            entity.Property(e => e.PersonalReview).HasColumnName("personal_review");
            entity.Property(e => e.PersonalTags).HasColumnName("personal_tags");
            entity.Property(e => e.Publisher).HasColumnName("publisher");
            entity.Property(e => e.Rating).HasColumnName("rating");
            entity.Property(e => e.ReadDate).HasColumnName("read_date");
            entity.Property(e => e.ReadStatus)
                .HasDefaultValue("READ")
                .HasColumnName("read_status");
            entity.Property(e => e.RecommendTo).HasColumnName("recommend_to");
            entity.Property(e => e.ScoreAtmosphere).HasColumnName("score_atmosphere");
            entity.Property(e => e.ScoreCharacters).HasColumnName("score_characters");
            entity.Property(e => e.ScoreDialogue).HasColumnName("score_dialogue");
            entity.Property(e => e.ScoreEmotion).HasColumnName("score_emotion");
            entity.Property(e => e.ScorePacing).HasColumnName("score_pacing");
            entity.Property(e => e.ScorePlot).HasColumnName("score_plot");
            entity.Property(e => e.ScoreStyle).HasColumnName("score_style");
            entity.Property(e => e.ScoreTranslation).HasColumnName("score_translation");
            entity.Property(e => e.SeriesCode).HasColumnName("series_code");
            entity.Property(e => e.SeriesName).HasColumnName("series_name");
            entity.Property(e => e.SeriesNo).HasColumnName("series_no");
            entity.Property(e => e.ShortSummary).HasColumnName("short_summary");
            entity.Property(e => e.TargetAudience).HasColumnName("target_audience");
            entity.Property(e => e.Title).HasColumnName("title");
            entity.Property(e => e.Translator).HasColumnName("translator");

            // Koleksiyon silinirse kitap silinmez, yalnızca koleksiyon bağı (CategoryId) null yapılır
            entity.HasOne(d => d.Category).WithMany(p => p.Books)
                .HasForeignKey(d => d.CategoryId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasOne(d => d.CreatedByUser).WithMany(p => p.Books).HasForeignKey(d => d.CreatedByUserId);
        });

        // Kitap - Yazar çoka-çok (M:N) ara tablosu
        modelBuilder.Entity<BookAuthor>(entity =>
        {
            entity.ToTable("book_authors");

            entity.HasIndex(e => new { e.BookId, e.AuthorId }, "IX_book_authors_book_id_author_id").IsUnique();

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.AuthorId).HasColumnName("author_id");
            entity.Property(e => e.BookId).HasColumnName("book_id");

            // Üzerinde kitap kaydı bulunan bir yazarın doğrudan silinmesini engeller (Restrict)
            entity.HasOne(d => d.Author).WithMany(p => p.BookAuthors)
                .HasForeignKey(d => d.AuthorId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(d => d.Book).WithMany(p => p.BookAuthors).HasForeignKey(d => d.BookId);
        });

        // Kullanıcıya özel koleksiyon/raf tablosu (Kullanıcı silinirse koleksiyonları da silinir: Cascade)
        modelBuilder.Entity<Category>(entity =>
        {
            entity.ToTable("categories");

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.MediaType).HasColumnName("media_type");
            entity.Property(e => e.Name).HasColumnName("name");
            entity.Property(e => e.UserId).HasColumnName("user_id");

            entity.HasOne(d => d.User).WithMany(p => p.Categories)
                .HasForeignKey(d => d.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // Ülkeler sözlük tablosu (Ülke kodu ve adı benzersizdir)
        modelBuilder.Entity<Country>(entity =>
        {
            entity.ToTable("countries");

            entity.HasIndex(e => e.Code, "IX_countries_code").IsUnique();

            entity.HasIndex(e => e.Name, "IX_countries_name").IsUnique();

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.Code).HasColumnName("code");
            entity.Property(e => e.Name).HasColumnName("name");
        });

        // Sistem oturum açma geçmişi (Analiz paneli istatistikleri için)
        modelBuilder.Entity<LoginLog>(entity =>
        {
            entity.ToTable("login_logs");

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.LoginAt).HasColumnName("login_at");
            entity.Property(e => e.UserId).HasColumnName("user_id");

            entity.HasOne(d => d.User).WithMany(p => p.LoginLogs).HasForeignKey(d => d.UserId);
        });

        // Film ve kitaplara ait çoklu afiş/kapak galerisi (Ana kayıt silinince görselleri de silinir: Cascade)
        modelBuilder.Entity<MediaImage>(entity =>
        {
            entity.ToTable("media_images");

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.BookId).HasColumnName("book_id");
            entity.Property(e => e.ImagePath).HasColumnName("image_path");
            entity.Property(e => e.IsPrimary).HasColumnName("is_primary");
            entity.Property(e => e.MediaType).HasColumnName("media_type");
            entity.Property(e => e.MovieId).HasColumnName("movie_id");

            entity.HasOne(d => d.Book).WithMany(p => p.MediaImages)
                .HasForeignKey(d => d.BookId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(d => d.Movie).WithMany(p => p.MediaImages)
                .HasForeignKey(d => d.MovieId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // Kişisel film arşivi ve dijital film ajandası tablosu
        modelBuilder.Entity<Movie>(entity =>
        {
            entity.ToTable("movies");

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.AdaptationType).HasColumnName("adaptation_type");
            entity.Property(e => e.AdaptedBookAuthor).HasColumnName("adapted_book_author");
            entity.Property(e => e.AdaptedBookId).HasColumnName("adapted_book_id");
            entity.Property(e => e.AdaptedBookTitle).HasColumnName("adapted_book_title");
            entity.Property(e => e.AdaptedBookType).HasColumnName("adapted_book_type");
            entity.Property(e => e.CategoryId).HasColumnName("category_id");
            entity.Property(e => e.Country).HasColumnName("country");
            entity.Property(e => e.CoverImage).HasColumnName("cover_image");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at");
            entity.Property(e => e.CreatedByUserId).HasColumnName("created_by_user_id");
            entity.Property(e => e.FavoriteCharacter).HasColumnName("favorite_character");
            entity.Property(e => e.LocalTitle).HasColumnName("local_title");
            entity.Property(e => e.LocationAddress).HasColumnName("location_address");
            entity.Property(e => e.MemorableQuote).HasColumnName("memorable_quote");
            entity.Property(e => e.MoodTags).HasColumnName("mood_tags");
            entity.Property(e => e.MovieGenre).HasColumnName("movie_genre");
            entity.Property(e => e.OriginalTitle).HasColumnName("original_title");
            entity.Property(e => e.OverallRating).HasColumnName("overall_rating");
            entity.Property(e => e.PageCode).HasColumnName("page_code");
            entity.Property(e => e.PersonalReview).HasColumnName("personal_review");
            entity.Property(e => e.PersonalTags).HasColumnName("personal_tags");
            entity.Property(e => e.ProductionCompany).HasColumnName("production_company");
            entity.Property(e => e.ProductionType).HasColumnName("production_type");
            entity.Property(e => e.Rating).HasColumnName("rating");
            entity.Property(e => e.RecommendTo).HasColumnName("recommend_to");
            entity.Property(e => e.ReleaseYear).HasColumnName("release_year");
            entity.Property(e => e.ScoreActing).HasColumnName("score_acting");
            entity.Property(e => e.ScoreCinematography).HasColumnName("score_cinematography");
            entity.Property(e => e.ScoreDialogue).HasColumnName("score_dialogue");
            entity.Property(e => e.ScoreDirecting).HasColumnName("score_directing");
            entity.Property(e => e.ScoreEditing).HasColumnName("score_editing");
            entity.Property(e => e.ScoreEmotion).HasColumnName("score_emotion");
            entity.Property(e => e.ScoreMusic).HasColumnName("score_music");
            entity.Property(e => e.ScoreStory).HasColumnName("score_story");
            entity.Property(e => e.SeriesName).HasColumnName("series_name");
            entity.Property(e => e.SeriesNo).HasColumnName("series_no");
            entity.Property(e => e.ShortSummary).HasColumnName("short_summary");
            entity.Property(e => e.WatchStatus)
                .HasDefaultValue("WATCHED")
                .HasColumnName("watch_status");
            entity.Property(e => e.WatchedDate).HasColumnName("watched_date");
            entity.Property(e => e.WatchedPlace).HasColumnName("watched_place");
            entity.Property(e => e.WatchedWith).HasColumnName("watched_with");

            entity.HasOne(d => d.AdaptedBook).WithMany(p => p.Movies)
                .HasForeignKey(d => d.AdaptedBookId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasOne(d => d.Category).WithMany(p => p.Movies)
                .HasForeignKey(d => d.CategoryId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasOne(d => d.CreatedByUser).WithMany(p => p.Movies).HasForeignKey(d => d.CreatedByUserId);
        });

        // Ortak kitap öneri havuzu tablosu (Katkıda bulunan kullanıcı silinse bile havuz kaydı korunur: SetNull)
        modelBuilder.Entity<ReferenceBook>(entity =>
        {
            entity.ToTable("reference_books");

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.AuthorName).HasColumnName("author_name");
            entity.Property(e => e.BookGenre).HasColumnName("book_genre");
            entity.Property(e => e.CoverImage).HasColumnName("cover_image");
            entity.Property(e => e.CreatedByUserId).HasColumnName("created_by_user_id");
            entity.Property(e => e.EditionInfo).HasColumnName("edition_info");
            entity.Property(e => e.EditorName).HasColumnName("editor_name");
            entity.Property(e => e.Illustrator).HasColumnName("illustrator");
            entity.Property(e => e.Language).HasColumnName("language");
            entity.Property(e => e.LocalTitle).HasColumnName("local_title");
            entity.Property(e => e.OriginalTitle).HasColumnName("original_title");
            entity.Property(e => e.PageCount).HasColumnName("page_count");
            entity.Property(e => e.Publisher).HasColumnName("publisher");
            entity.Property(e => e.SeriesName).HasColumnName("series_name");
            entity.Property(e => e.SeriesNo).HasColumnName("series_no");
            entity.Property(e => e.TargetAudience).HasColumnName("target_audience");
            entity.Property(e => e.Translator).HasColumnName("translator");

            entity.HasOne(d => d.CreatedByUser).WithMany(p => p.ReferenceBooks)
                .HasForeignKey(d => d.CreatedByUserId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        // Ortak film öneri havuzu tablosu
        modelBuilder.Entity<ReferenceMovie>(entity =>
        {
            entity.ToTable("reference_movies");

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.AdaptationType).HasColumnName("adaptation_type");
            entity.Property(e => e.AdaptedBookAuthor).HasColumnName("adapted_book_author");
            entity.Property(e => e.AdaptedBookTitle).HasColumnName("adapted_book_title");
            entity.Property(e => e.AdaptedBookType).HasColumnName("adapted_book_type");
            entity.Property(e => e.Country).HasColumnName("country");
            entity.Property(e => e.CoverImage).HasColumnName("cover_image");
            entity.Property(e => e.CreatedByUserId).HasColumnName("created_by_user_id");
            entity.Property(e => e.LocalTitle).HasColumnName("local_title");
            entity.Property(e => e.MovieGenre).HasColumnName("movie_genre");
            entity.Property(e => e.OriginalTitle).HasColumnName("original_title");
            entity.Property(e => e.PageCode).HasColumnName("page_code");
            entity.Property(e => e.ProductionCompany).HasColumnName("production_company");
            entity.Property(e => e.ProductionType).HasColumnName("production_type");
            entity.Property(e => e.ReleaseYear).HasColumnName("release_year");
            entity.Property(e => e.SeriesName).HasColumnName("series_name");
            entity.Property(e => e.SeriesNo).HasColumnName("series_no");

            entity.HasOne(d => d.CreatedByUser).WithMany(p => p.ReferenceMovies).HasForeignKey(d => d.CreatedByUserId);
        });

        // Kullanıcı yetki rolleri tablosu (Admin, Editor, Member)
        modelBuilder.Entity<Role>(entity =>
        {
            entity.ToTable("roles");

            entity.HasIndex(e => e.RoleName, "IX_roles_role_name").IsUnique();

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.RoleName).HasColumnName("role_name");
        });

        // Sistem kullanıcı hesapları tablosu (Üzerinde kullanıcı bulunan bir rol silinemez: Restrict)
        modelBuilder.Entity<User>(entity =>
        {
            entity.ToTable("users");

            entity.HasIndex(e => e.Email, "IX_users_email").IsUnique();

            entity.HasIndex(e => e.Username, "IX_users_username").IsUnique();

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.Bio).HasColumnName("bio");
            entity.Property(e => e.BirthDate).HasColumnName("birth_date");
            entity.Property(e => e.Country)
                .HasDefaultValue("Türkiye (TR)")
                .HasColumnName("country");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("CURRENT_TIMESTAMP")
                .HasColumnName("created_at");
            entity.Property(e => e.DislikedGenres).HasColumnName("disliked_genres");
            entity.Property(e => e.DisplayName).HasColumnName("display_name");
            entity.Property(e => e.Email).HasColumnName("email");
            entity.Property(e => e.IsActive)
                .HasDefaultValue(1)
                .HasColumnName("is_active");
            entity.Property(e => e.LikedGenres).HasColumnName("liked_genres");
            entity.Property(e => e.PasswordHash).HasColumnName("password_hash");
            entity.Property(e => e.RoleId).HasColumnName("role_id");
            entity.Property(e => e.Username).HasColumnName("username");

            entity.HasOne(d => d.Role).WithMany(p => p.Users)
                .HasForeignKey(d => d.RoleId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        OnModelCreatingPartial(modelBuilder);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}