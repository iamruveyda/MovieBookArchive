# flatpickr (Yerel Kopya)

Bu klasör, [flatpickr](https://flatpickr.js.org/) tarih seçici kütüphanesinin
CDN yerine yerel olarak kullanılan dosyalarını içerir.

## Dosyalar ve CDN Karşılıkları

| Yerel Dosya         | CDN Adresi                                                    | Görevi                                   |
| ------------------- | ------------------------------------------------------------- | ---------------------------------------- |
| `flatpickr.min.css` | https://cdn.jsdelivr.net/npm/flatpickr/dist/flatpickr.min.css | Takvimin temel görünümü (stil)           |
| `dark.css`          | https://cdn.jsdelivr.net/npm/flatpickr/dist/themes/dark.css   | Koyu tema (isteğe bağlı)                 |
| `flatpickr.js`      | https://cdn.jsdelivr.net/npm/flatpickr                        | Ana kütüphane (takvimin çalışma mantığı) |
| `tr.js`             | https://cdn.jsdelivr.net/npm/flatpickr/dist/l10n/tr.js        | Türkçe dil desteği (ay ve gün adları)    |

## Kullanım

```html
<link rel="stylesheet" href="lib/flatpickr/flatpickr.min.css" />
<link rel="stylesheet" href="lib/flatpickr/dark.css" />

<script src="lib/flatpickr/flatpickr.js"></script>
<script src="lib/flatpickr/tr.js"></script>

<script>
  flatpickr("#tarih", { locale: "tr" });
</script>
```

## Notlar

- Script sırası önemlidir: `tr.js`, `flatpickr.js` dosyasından **sonra** yüklenmelidir.
- `dark.css` kullanılmayacaksa silinebilir, projeye bir etkisi olmaz.
- Güncelleme için yukarıdaki CDN adreslerinden dosyaları yeniden indirip aynı isimle üzerine yazın.
