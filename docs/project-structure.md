# Proje Klasör Ağacı ve Katman Mimarisi

ASP.NET Core MVC tasarım desenini (Model-View-Controller Design Pattern) temel alarak iş mantığını, veri erişim katmanını, yardımcı servisleri ve kullanıcı arayüzü görünümlerini birbirinden izole eden modüler bir dizin yapısına sahiptir.

## Güncel Dizin Yapısı

Proje kök dizininde klasör yapısını yeniden oluşturmak veya güncellemek için aşağıdaki uçbirim (terminal) komutu kullanılır:

```bash
# Kök dizindeki tüm klasörleri ve dosyaları ASCII ağaç biçiminde çıktı verir
tree /F /A
```

Uygulamanın temizlenmiş ve yayına hazır güncel dosya ağacı aşağıda yer almaktadır:

```text
MovieBookArchive/
|   .gitignore
|   appsettings.Development.json        # Geliştirme ortamı günlükleme ayarları
|   appsettings.json                    # SQLite veritabanı bağlantı dizesi ve genel ayarlar
|   MovieBookArchive.csproj             # .NET 10.0 proje ve NuGet paket bağımlılıkları
|   Program.cs                          # DI servisleri, Cookie kimlik doğrulama ve rota yapılandırması
|   README.md                           # Kurulum komutları, mimari özet ve ekran görüntüleri
|
+---Controllers                         # HTTP isteklerini ve iş mantığını yöneten denetleyiciler
|       AccountController.cs            # Profil güncelleme, hedefler ve parola değiştirme
|       AnalyticsController.cs          # Yönetici ve Editör için sistem/havuz istatistik panosu
|       AuthController.cs               # Kayıt ol (Register), giriş (Login), çıkış ve erişim reddi
|       BookController.cs               # Kişisel kitap kataloğu, okuma ajandası ve M:N yazar yönetimi
|       CategoryController.cs           # Kullanıcıya özel koleksiyon / raf yönetimi
|       HomeController.cs               # Tanıtım sayfası ve kişisel ajanda ana panosu
|       MovieController.cs              # Kişisel film kataloğu, izleme ajandası ve öneri tamamlama
|       ReferenceBookController.cs      # Ortak kitap öneri havuzu ve üye katkısı onaylama
|       ReferenceMovieController.cs     # Ortak film öneri havuzu ve üye katkısı onaylama
|       UserController.cs               # Yalnızca Admin: kullanıcı, rol atama ve parola sıfırlama
|
+---database
|       archive.db                      # Yerel SQLite ilişkisel veritabanı dosyası
|
+---docs                                # Teknik mimari belgeler ve DIYAGRAM/README görselleri
|   |   controllers-and-roles.md        # Denetleyici sorumluluk matrisi ve 3'lü rol yetki kuralları
|   |   erd-diagram.drawio              # Düzenlenebilir veritabanı ER diyagramı kaynak dosyası
|   |   project-structure.md            # Klasör ağacı ve katman mimarisi dokümanı
|   \---screenshots                     # README.md içinde gösterilen arayüz ekran görüntüleri
|
+---Helpers                             # Tekrar kullanılabilir yardımcı sınıflar
|       ArchiveHelper.cs                # Tarih ayrıştırma, puan hesaplama ve ortak katalog yardımcıları
|       SecurityHelper.cs               # SHA-256 parola özetleme (hashing) ve doğrulama
|
+---Models                              # Database-First ile archive.db'den üretilen EF Core varlıkları
|       AppDbContext.cs                 # Veritabanı bağlam sınıfı ve tablo/ilişki yapılandırmaları
|       Author.cs                       # Yazarlar sözlüğü varlığı
|       Book.cs                         # Kişisel kitap ve okuma ajandası varlığı
|       BookAuthor.cs                   # Kitap–Yazar çoka çok (M:N) ara tablo varlığı
|       Category.cs                     # Kullanıcıya özel koleksiyon/raf varlığı
|       Country.cs                      # Ülkeler referans varlığı
|       ErrorViewModel.cs               # Hata sayfası görünüm modeli
|       LoginLog.cs                     # Kullanıcı oturum giriş geçmişi varlığı
|       MediaImage.cs                   # Base64 WebP formatında çoklu afiş/kapak galerisi varlığı
|       Movie.cs                        # Kişisel film ve izleme ajandası varlığı
|       ReferenceBook.cs                # Editör onaylı ortak kitap öneri havuzu varlığı
|       ReferenceMovie.cs               # Editör onaylı ortak film öneri havuzu varlığı
|       Role.cs                         # Sistem rolleri (Admin, Editor, Member) varlığı
|       User.cs                         # Kullanıcı hesap, profil ve yıllık hedef varlığı
|
+---Properties
|       launchSettings.json             # Yerel geliştirme sunucusu port ve profil ayarları
|
+---Services                            # Bağımlılık enjeksiyonu ile çalışan uygulama servisleri
|       FileUploadService.cs            # SkiaSharp ile görsel boyutlandırma, WebP sıkıştırma ve Base64 dönüşümü
|       IFileUploadService.cs           # Görsel yükleme servisi arayüzü (Interface)
|
+---Views                               # Razor sözdizimiyle yazılmış kullanıcı arayüzü görünümleri
|   |   _ViewImports.cshtml             # Ortak TagHelper ve ad alanı (namespace) tanımları
|   |   _ViewStart.cshtml               # Varsayılan ana şablon (_Layout) ataması
|   |
|   +---Account
|   |       Profile.cshtml              # Rol bazlı hesap ayarları ve şifre değiştirme ekranı
|   |
|   +---Analytics
|   |       Index.cshtml                # Sistem ve öneri havuzu analiz grafikleri/kartları
|   |
|   +---Auth
|   |       AccessDenied.cshtml         # Yetkisiz erişim (403) uyarı sayfası
|   |       Login.cshtml                # Kullanıcı oturum açma formu
|   |       Register.cshtml             # Anlık parola kuralı denetimli yeni üyelik formu
|   |
|   +---Book
|   |       Details.cshtml              # Kitap dijital ajanda ve alıntı okuma defteri
|   |       EditJournal.cshtml          # Kriter bazlı yıldız puanlama ve inceleme düzenleme ekranı
|   |       Index.cshtml                # Kişisel kitap arşivi kart/liste görünümü ve filtreler
|   |       _BookModals.cshtml          # Kitap ekleme, düzenleme ve silme AJAX pencereleri
|   |
|   +---Category
|   |       Index.cshtml                # Kişisel koleksiyon ve raf yönetim sayfası
|   |
|   +---Home
|   |       About.cshtml                # Platform hakkında, kullanım şartları ve gizlilik bilgileri
|   |       Index.cshtml                # Oturum durumuna göre karşılama veya ajanda panosu yönlendiricisi
|   |       _AgendaHome.cshtml          # Giriş yapmış kullanıcılar için takvimli kişisel özet panosu
|   |       _Landing.cshtml             # Ziyaretçiler için karşılama (Landing) sayfası
|   |
|   +---Movie
|   |       Details.cshtml              # Film dijital ajanda ve replik okuma defteri
|   |       EditJournal.cshtml          # Kriter bazlı yıldız puanlama ve inceleme düzenleme ekranı
|   |       Index.cshtml                # Kişisel film arşivi kart/liste görünümü ve yıl kaydırıcısı
|   |       _CreateMovieModal.cshtml    # Otomatik tamamlama destekli yeni film ekleme penceresi
|   |       _EditMovieModal.cshtml      # Çoklu afiş önizlemeli film düzenleme penceresi
|   |
|   +---ReferenceBook
|   |       Index.cshtml                # Sayfalamalı kitap öneri havuzu ve üye katkıları ekranı
|   |       _RefBookModals.cshtml       # Havuza kitap ekleme ve düzenleme pencereleri
|   |
|   +---ReferenceMovie
|   |       Index.cshtml                # Sayfalamalı film öneri havuzu ve üye katkıları ekranı
|   |       _RefMovieModals.cshtml      # Havuza film ekleme ve düzenleme pencereleri
|   |
|   +---Shared
|   |       Error.cshtml                # Genel hata yakalama görünümü
|   |       _Layout.cshtml              # Üst menü, rol bazlı navigasyon ve alt bilgi iskeleti
|   |       _Layout.cshtml.css          # Ana şablona özel izole stiller
|   |       _ValidationScriptsPartial.cshtml # İstemci taraflı form doğrulama betikleri
|   |
|   \---User
|           Index.cshtml                # Admin kullanıcı listeleme, rol değiştirme ve silme ekranı
|
\---wwwroot                             # Dış ağ gerektirmeyen yerel statik varlıklar
    |   favicon.ico
    |
    +---css
    |       site.css                    # Koyu tema renk değişkenleri ve özel bileşen stilleri
    |
    +---images
    |       otium-logo.png              # Uygulama logosu
    |
    +---js
    |       book-catalog.js             # Kitap kataloğu AJAX CRUD ve modal sıfırlama betiği
    |       journal-editor.js           # Yıldızlı puanlama ve dinamik alıntı/replik düzenleyici
    |       movie-catalog.js            # Film kataloğu AJAX CRUD, yıl kaydırıcısı ve modal sıfırlama
    |       reference-book.js           # Kitap öneri havuzu AJAX ve 20'şerli sayfalama betiği
    |       reference-movie.js          # Film öneri havuzu AJAX ve 20'şerli sayfalama betiği
    |       site.js                     # Bildirim (Toast) ve genel arayüz yardımcıları
    |
    \---lib                             # Çevrimdışı çalışan yerel ön yüz kütüphaneleri
        +---bootstrap
        +---bootstrap-icons
        +---flatpickr
        +---font-awesome
        +---fonts
        +---jquery
        +---jquery-validation
        \---jquery-validation-unobtrusive

```

## Katman ve Klasör Sorumlulukları

| Dizin / Dosya      | Mimari Katman                                       | Temel Görevi ve Kapsamı                                                                                                                  |
| ------------------ | --------------------------------------------------- | ---------------------------------------------------------------------------------------------------------------------------------------- |
| **`Controllers/`** | Sunum ve İş Mantığı (Presentation & Business Logic) | İstemciden gelen HTTP isteklerini karşılar, yetkilendirme kurallarını denetler ve veri işlemlerini yönetir.                              |
| **`Models/`**      | Veri Modeli (Data Model)                            | Veritabanı öncelikli yaklaşım (Database-First) ile `archive.db` üzerinden üretilen C# varlık sınıfları ve `AppDbContext` yer alır.       |
| **`Views/`**       | Kullanıcı Arayüzü (User Interface)                  | Razor sözdizimiyle yazılmış sayfaları ve tekrar kullanılabilir parçalı görünümleri (Partial Views) barındırır.                           |
| **`Services/`**    | Uygulama Servisleri (Application Services)          | Görsel ölçekleme, WebP sıkıştırma ve Base64 kodlama işlemlerini yürüten `FileUploadService` arayüz ve uygulamasını içerir.               |
| **`Helpers/`**     | Yardımcı Sınıflar (Utility Helpers)                 | Şifre özetleme (SHA-256 Hashing) işlemleri için `SecurityHelper` ve ortak tarih/puan dönüşümleri için `ArchiveHelper` sınıflarını tutar. |
| **`database/`**    | Veri Depolama (Data Storage)                        | Uygulamanın tüm ilişkisel tablolarını ve sıkıştırılmış görsel verilerini barındıran yerel `archive.db` dosyasını saklar.                 |
| **`wwwroot/`**     | Statik Varlıklar (Static Assets)                    | Dış ağ bağlantısına ihtiyaç duymadan çalışan yerel CSS, JavaScript modülleri, yazı tipleri ve ön yüz kütüphanelerini sunar.              |
| **`Program.cs`**   | Uygulama Başlatıcı (Entry Point)                    | Bağımlılık enjeksiyonu (Dependency Injection), çerez tabanlı kimlik doğrulama (Cookie Authentication) ve rota yapılandırmasını kurar.    |

---
