# Denetleyici Ayrımı ve Rol Yetkilendirme Mimarisi

Uygulama mimarisi, sorumlulukların ayrılması ilkesine (Separation of Concerns) dayanır. Her temel veritabanı varlığı ve iş alanı kendi denetleyici (Controller) sınıfı üzerinden yönetilir; böylece rol değişikliklerinde kullanıcı verilerinin kaybolması önlenir ve kod bakımı kolaylaşır.

## Denetleyici Sorumluluk Matrisi

| Denetleyici (Controller)       | İlişkili Tablolar (Tables)                                                          | Erişim Yetkisi (Roles)      | Sorumluluk Alanı                                                                                                                         |
| ------------------------------ | ----------------------------------------------------------------------------------- | --------------------------- | ---------------------------------------------------------------------------------------------------------------------------------------- |
| **`MovieController`**          | `movies`, `media_images`, `categories`, `reference_movies`                          | Admin, Editor, Member       | Kullanıcının kişisel film arşivini, çoklu afiş galerisini, izleme ajandasını ve öneri havuzu tamamlama aramalarını yönetir.              |
| **`BookController`**           | `books`, `authors`, `book_authors`, `media_images`, `categories`, `reference_books` | Admin, Editor, Member       | Kullanıcının kişisel kitap arşivini, çoklu kapak galerisini, okuma ajandasını ve çoka çok (Many-to-Many) yazar eşleştirmelerini yürütür. |
| **`ReferenceMovieController`** | `reference_movies`, `movies`                                                        | Admin, Editor               | Ortak film öneri havuzunu yönetir ve üyelerin kataloğa eklediği nitelikli filmleri havuza kopyalayarak onaylar.                          |
| **`ReferenceBookController`**  | `reference_books`, `books`                                                          | Admin, Editor               | Ortak kitap öneri havuzunu, baskı ve çeviri bilgilerini yönetir; üye katkılarını havuza aktarır.                                         |
| **`CategoryController`**       | `categories`, `movies`, `books`                                                     | Admin, Editor, Member       | Her kullanıcının yalnızca kendisine ait özel film ve kitap koleksiyonlarını (raflarını) oluşturmasını ve filtrelemesini sağlar.          |
| **`UserController`**           | `users`, `roles`, `login_logs`                                                      | Yalnızca Admin              | Kayıtlı üyeleri ve yönetim ekibini listeler; rol atama, hesap aktif/pasif yapma, parola sıfırlama ve hesap silme işlemlerini yürütür.    |
| **`AnalyticsController`**      | `users`, `movies`, `books`, `reference_movies`, `reference_books`, `login_logs`     | Admin, Editor               | Yönetici için sistem ve kullanıcı istatistiklerini; Editör için öneri havuzu doluluk ve eksik kapak analizlerini sunar.                  |
| **`AccountController`**        | `users`, `countries`                                                                | Admin, Editor, Member       | Oturum açan kullanıcının profil bilgilerini, ülkesini, yıllık izleme/okuma hedeflerini ve parolasını güncellemesini sağlar.              |
| **`AuthController`**           | `users`, `roles`, `login_logs`                                                      | Herkese Açık (Anonymous)    | Kullanıcı kayıt (Register), oturum açma (Login), çıkış (Logout) ve yetkisiz erişim (AccessDenied) süreçlerini yönetir.                   |
| **`HomeController`**           | `movies`, `books`, `users`                                                          | Herkese Açık / Giriş Yapmış | Ziyaretçilere tanıtım sayfasını, oturum açmış kullanıcılara ise kişisel izleme/okuma özet panosunu sunar.                                |

> **Mimari Not (Çoka Çok İlişki Yönetimi):** Yazarlar (`authors`) ile kitaplar (`books`) arasındaki çoka çok ilişki (`book_authors`), ayrı bir yazar yönetim sayfası yerine doğrudan `BookController` içerisindeki kayıt ve güncelleme akışında yönetilir. Kullanıcı kitap eklerken yazar adını girdiğinde sistem `authors` tablosunu sorgular; yazar mevcutsa mevcut kimlik (`id`) ile `book_authors` bağlantısı kurulur, mevcut değilse yeni yazar kaydı oluşturulur. Bu tasarım hem kullanıcı deneyimini sadeleştirir hem de veritabanında mükerrer yazar kayıtlarını engeller.

## Üç Kademeli Rol ve Veri İzolasyonu Kuralları

1. **Yönetici (Admin):**
   - Sistemdeki tüm kullanıcı hesaplarını ve rolleri yönetir.
   - Sistem güvenliği gereği, aktif tek yöneticinin kendi rolünü düşürmesi veya kendi hesabını silmesi engellenmiştir.
2. **Editör (Editor):**
   - Kullanıcı yönetimi ekranlarına erişemez (`403 AccessDenied`).
   - Üyelerin kataloğa eklediği eserlerdeki yazım veya bilgi eksikliklerini düzenleyebilir ve onay butonuyla eserin temel katalog bilgilerini ortak öneri havuzuna kopyalayabilir.
   - Gizlilik kuralı gereği üyelerin kişisel puanlarını, izleme/okuma tarihlerini ve özel ajanda notlarını göremez.
3. **Kullanıcı (Member):**
   - Kendi kişisel film ve kitap arşivini, özel koleksiyonlarını ve ajanda kayıtlarını oluşturur.
   - Sahiplik kontrolü (`created_by_user_id`) gereği yalnızca kendi eklediği kayıtlar üzerinde düzenleme ve silme işlemi gerçekleştirebilir.

## Hazır Sistem Hesapları (Demo Giriş Bilgileri)

Yerel veritabanı (`database/archive.db`) içerisinde sistem değerlendirmesi ve rol testleri için aşağıdaki hazır hesaplar tanımlıdır:

| Rol                    | Kullanıcı Adı                           | E-Posta                     | Parola        | Kapsam                                               |
| ---------------------- | --------------------------------------- | --------------------------- | ------------- | ---------------------------------------------------- |
| **Yönetici (Admin)**   | `admin`                                 | `admin@archive.local`       | `admin123`    | Tam sistem, kullanıcı/rol yönetimi ve analiz erişimi |
| **Editör (Editor)**    | `thefinalcut`                           | `thefinalcut@archive.local` | `Editor1234!` | Ortak öneri havuzu yönetimi ve üye katkı onayı       |
| **Kullanıcı (Member)** | _(Kayıt Ol ekranından oluşturulabilir)_ | —                           | —             | Bireysel arşiv, koleksiyon ve ajanda testleri        |

---
