# MovieBookArchive (Otium) — Kişisel Film ve Kitap Arşivi Yönetim Sistemi

Kullanıcıların kişisel film izleme ve kitap okuma geçmişlerini kayıt altına alabildiği, eserlere ait çoklu afiş ve kapak galerileri oluşturabildiği, özel koleksiyonlar (raflar) yönetebildiği ve rol tabanlı yetkilendirme ile çalışan web tabanlı bir arşiv yönetim uygulamasıdır.

## Mimari Yaklaşım ve Temel Özellikler

- **Veritabanı Öncelikli Tasarım:** İlişkisel veritabanı şeması yerel **SQLite** üzerinde tasarlanmış, uygulama katmanındaki varlık sınıfları (Entity Classes) ve bağlam sınıfı (`AppDbContext`) **Entity Framework Core** iskele oluşturma (Scaffolding) araçlarıyla doğrudan veritabanından üretilmiştir.
- **Tek Varlık – Tek Denetleyici İlkesi (Separation of Concerns):** Veritabanındaki her temel varlık ve iş alanı (`Movie`, `Book`, `ReferenceMovie`, `ReferenceBook`, `Category`, `User`, `Analytics`, `Account`, `Auth`, `Home`) birbirinden bağımsız denetleyici (Controller) sınıfları üzerinden yönetilir.
- **Çoka Çok İlişki Yönetimi:** Kitaplar ile yazarlar arasındaki ilişki `book_authors` ara tablosu (Junction Table) üzerinden kurulur. Yeni kitap kaydı sırasında yazar adı veritabanında sorgulanır; mevcutsa ilgili yazar kimliği (`id`) eşleştirilir, yoksa yeni yazar kaydı oluşturularak veri tekrarı önlenir.
- **Üç Kademeli Rol ve Yetki Yapısı:**
  - **Yönetici (Admin):** Sistem genelindeki kullanıcı hesaplarını, rol atamalarını, parola sıfırlama işlemlerini ve sistem analizlerini yönetir.
  - **Editör (Editor):** Üyelerin kataloğa eklediği eserlerdeki yazım ve bilgi hatalarını düzenler; nitelikli kayıtları ortak öneri havuzuna (`reference_movies`, `reference_books`) onaylayarak kopyalar.
  - **Kullanıcı (Member):** Kendi kişisel film ve kitap arşivini, izleme/okuma ajandasını ve özel koleksiyonlarını yönetir; yalnızca kendi oluşturduğu kayıtlar üzerinde düzenleme ve silme yetkisine sahiptir.
- **Yerel Görsel Sıkıştırma ve Çevrimdışı Çalışma:** Yüklenen afiş ve kapak görselleri sunucu tarafında **SkiaSharp** kütüphanesi ile orantılı biçimde yeniden boyutlandırılır, **WebP** formatında sıkıştırılır ve kırık bağlantı riskini ortadan kaldırmak için doğrudan veritabanına (`media_images`) Base64 biçiminde kaydedilir. Tüm ön yüz kütüphaneleri (Bootstrap, Bootstrap Icons, Font Awesome, jQuery, Flatpickr) yerel `wwwroot/lib` dizininden sunulur.

## Teknoloji Yığını (Technology Stack)

| Katman                               | Kullanılan Teknoloji                 | Açıklama                                            |
| ------------------------------------ | ------------------------------------ | --------------------------------------------------- |
| **Arka Uç (Backend)**                | ASP.NET Core MVC (.NET 10.0 SDK)     | Model-View-Controller mimarisi ve C# sunucu mantığı |
| **Veritabanı (Database)**            | SQLite (`database/archive.db`)       | Yerel, taşınabilir ilişkisel veritabanı             |
| **ORM**                              | Entity Framework Core                | Database-First model üretimi ve LINQ sorgulama      |
| **Görsel İşleme (Image Processing)** | SkiaSharp                            | Sunucu taraflı ölçekleme ve WebP sıkıştırma         |
| **Ön Uç (Frontend)**                 | Razor View, Bootstrap 5, jQuery AJAX | Sayfa yenilenmeden Modal tabanlı CRUD işlemleri     |

---

## Gereksinimler ve Kurulum (Prerequisites & Setup)

Projeyi yerel bilgisayarınızda çalıştırmak için yalnızca **.NET 10.0 SDK** kurulu olmalıdır. Hazır yapılandırılmış yerel veritabanı dosyası (`database/archive.db`) depo içerisinde yer almaktadır.

### Terminal Çalıştırma ve Geliştirme Komutları

Proje kök dizininde bir terminal açarak aşağıdaki komutları ihtiyacınıza göre çalıştırabilirsiniz:

```bash
# Proje bağımlılıklarını (NuGet paketlerini) indirir ve çözümü derler
dotnet restore
dotnet build

# Uygulamayı başlatır (varsayılan adres üzerinden yerel sunucuyu ayağa kaldırır)
dotnet run

# Kod veya görünüm dosyalarında yapılan değişiklikleri anında algılayarak uygulamayı canlı yeniler
dotnet watch run

# Önceki derleme çıktılarını (bin ve obj içeriklerini) temizler
dotnet clean

```

### Veritabanı Şemasından Modelleri Güncelleme (Database-First Scaffolding)

Yerel SQLite veritabanı (`database/archive.db`) üzerinde tablo veya sütun değişikliği yapıldığında, `Models/` klasöründeki varlık sınıflarını ve `AppDbContext.cs` dosyasını veritabanı şemasıyla yeniden eşitlemek için aşağıdaki komutu çalıştırın:

```bash
# Mevcut SQLite veritabanı şemasını okuyarak Models dizinindeki tüm C# sınıflarını üzerine yazarak günceller
dotnet ef dbcontext scaffold "Data Source=database/archive.db" Microsoft.EntityFrameworkCore.Sqlite -o Models -c AppDbContext --force

```

## Proje Klasör Yapısı (Project Directory Structure)

```text
MovieBookArchive/
├── Controllers/        # Varlık bazlı ayrıştırılmış MVC denetleyici sınıfları
├── database/           # Yerel SQLite veritabanı dosyası (archive.db)
├── Helpers/            # Ortak güvenlik (SHA-256) ve arşiv yardımcı sınıfları
├── Models/             # Database-First ile üretilmiş varlık modelleri ve AppDbContext
├── Properties/         # Yerel başlatma ve profil ayarları (launchSettings.json)
├── Services/           # Görsel sıkıştırma ve dosya yükleme servisleri
├── Views/              # Razor görünümleri ve modüler Partial View şablonları
├── wwwroot/            # Yerel CSS, JavaScript modülleri, yazı tipleri ve lib kütüphaneleri
├── appsettings.json    # Veritabanı bağlantı dizesi ve temel uygulama ayarları
├── MovieBookArchive.csproj
└── Program.cs          # Servis kayıtları, kimlik doğrulama ve yönlendirme yapılandırması

```

## Veritabanı Diyagramı (Database ER Diagram)

Bu projede **Database-First (Veritabanı Öncelikli)** yaklaşım benimsenmiştir. İlişkisel veritabanı şeması öncelikle yerel SQLite (`database/archive.db`) üzerinde oluşturulmuş; ardından C# varlık modelleri (Entity Classes) ve `AppDbContext` sınıfı **Entity Framework Core Scaffolding** aracıyla doğrudan veritabanından üretilmiştir.

- **Düzenlenebilir ER Diyagramı Dosyası:** [docs/erd-diagram.drawio](docs/erd-diagram.drawio) _(VS Code Draw.io eklentisi veya diagrams.net ile görüntülenebilir)_

## Ekran Görüntüleri (Screenshots)

|                 Karşılama Ekranı                  |             Kişisel Ajanda ve Ana Panel             |
| :-----------------------------------------------: | :-------------------------------------------------: |
| ![Karşılama Ekranı](docs/screenshots/landing.png) | ![Kişisel Ajanda](docs/screenshots/home-agenda.png) |

|                  Film Ajandası Düzenleme                  |                 Kitap Ajandası Düzenleme                  |
| :-------------------------------------------------------: | :-------------------------------------------------------: |
| ![Film Ajandası](docs/screenshots/movie-edit-journal.png) | ![Kitap Ajandası](docs/screenshots/book-edit-journal.png) |

---
