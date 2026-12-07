/*
- Dosya Adı: wwwroot/js/book-catalog.js
- Açıklama: Kişisel kitap kataloğu sayfasındaki (Book/Index) yeni koleksiyon oluşturma,
-           ortak kitap öneri havuzundan anlık otomatik tamamlama (autocomplete),
-           AJAX tabanlı kitap ekleme/düzenleme/silme, birincil kapak sabitleme ve
-           modal kapandığında form alanlarını sıfırlama işlemlerini yönetir.
 */

$(function () {
  let suggestTimer = null; // Gecikmeli arama (debounce) zamanlayıcısı

  // --- 1. Ekleme Penceresi Kapandığında Formu Sıfırlama ---
  // İptal, X veya pencere dışına tıklandığında form verilerini ve öneri kutusunu temizler
  $("#createBookModal").on("hidden.bs.modal", function () {
    const form = $("#createBookForm")[0];
    if (form) form.reset();

    $("#createReferenceBookId").val("");
    $("#createBookNewCollection").addClass("d-none").val("");
    $("#bookSuggestionBox").addClass("d-none").empty();
    $('#createBookForm input[name="genres"]').prop("checked", false);
  });

  // --- 2. Koleksiyon Seçim Kutusu Dinamik Giriş Alanı ---
  // "+ Yeni Koleksiyon Oluştur" (-1) seçildiğinde özel koleksiyon adı kutusunu açar
  $("#createBookCategorySelect").change(function () {
    const isNew = $(this).val() === "-1";
    $("#createBookNewCollection").toggleClass("d-none", !isNew).val("");
    if (isNew) $("#createBookNewCollection").focus();
  });

  $("#editBookCategorySelect").change(function () {
    const isNew = $(this).val() === "-1";
    $("#editBookNewCollection").toggleClass("d-none", !isNew).val("");
    if (isNew) $("#editBookNewCollection").focus();
  });

  // --- 3. Ortak Kitap Öneri Havuzundan Anlık Baskı/Yazar Önerisi ---
  $("#createBookTitle").on("input", function () {
    clearTimeout(suggestTimer);
    $("#createReferenceBookId").val(""); // Manuel değişiklikte havuz bağlantısını sıfırla

    const q = $(this).val().trim();
    const box = $("#bookSuggestionBox");
    if (q.length < 2) {
      box.addClass("d-none").empty();
      return;
    }

    // Kullanıcı yazmayı bıraktıktan 250 ms sonra sunucudan eşleşmeleri sorgula
    suggestTimer = setTimeout(() => {
      $.get("/Book/SearchSuggestions", { q: q }, function (items) {
        if (!items || items.length === 0) {
          box.addClass("d-none").empty();
          return;
        }

        box.empty();
        items.forEach((item) => {
          const meta = [
            item.authorName,
            item.publisher,
            item.translator ? `Çev: ${item.translator}` : null,
          ]
            .filter(Boolean)
            .join(" • ");

          const btn = $(`
                        <button type="button" class="list-group-item list-group-item-action bg-dark text-white border-secondary small py-2">
                            <div class="fw-semibold">${item.localTitle} <span class="text-secondary">(${item.originalTitle || ""})</span></div>
                            <small class="text-book-accent">${meta}</small>
                        </button>
                    `);

          // Seçilen önerinin tüm baskı ve künye bilgilerini forma otomatik doldur
          btn.click(() => {
            $("#createReferenceBookId").val(item.id);
            $("#createBookTitle").val(item.localTitle);
            $("#createBookOriginalTitle").val(item.originalTitle || "");
            $("#createBookAuthor").val(item.authorName || "");
            $("#createBookSeriesName").val(item.seriesName || "");
            $("#createBookSeriesNo").val(item.seriesNo || "");
            $("#createBookPublisher").val(item.publisher || "");
            $("#createBookEdition").val(item.editionInfo || "");
            $("#createBookPageCount").val(item.pageCount || "");
            $("#createBookAudience").val(item.targetAudience || "Y");
            $("#createBookTranslator").val(item.translator || "");
            $("#createBookEditor").val(item.editorName || "");
            $("#createBookIllustrator").val(item.illustrator || "");
            $("#createBookLanguage").val(item.language || "TR");

            // Tür etiketlerini virgülle ayrılmış metinden ayıklayıp işaretle
            const genres = (item.bookGenre || "").split(", ");
            $('#createBookForm input[name="genres"]').each(function () {
              $(this).prop("checked", genres.includes($(this).val()));
            });

            box.addClass("d-none");
          });

          box.append(btn);
        });

        box.removeClass("d-none");
      });
    }, 250);
  });

  // --- 4. Yeni Kitap Kaydetme (AJAX Multipart FormData) ---
  $("#btnSaveBook").click(function () {
    if (!$("#createBookTitle").val().trim()) {
      showToast("Kitap adı zorunludur.", false);
      return;
    }

    const formData = new FormData($("#createBookForm")[0]);
    $.ajax({
      url: "/Book/Create",
      type: "POST",
      data: formData,
      processData: false,
      contentType: false,
      success: function (res) {
        showToast(res.message, res.success);
        if (res.success) setTimeout(() => location.reload(), 650);
      },
    });
  });

  // --- 5. Düzenleme Penceresini Mevcut Kayıt Verileriyle Doldurma ---
  $(".btn-edit-book").click(function () {
    const btn = $(this);
    $("#editBookId").val(btn.data("id"));
    $("#editBookAudience").val(btn.data("targetaudience") || "Y");
    $("#editBookSeriesNo").val(btn.data("seriesno"));
    $("#editBookAuthor").val(btn.data("authorname"));
    $("#editBookTitle").val(btn.data("title"));
    $("#editBookOriginalTitle").val(btn.data("originaltitle"));
    $("#editBookSeriesName").val(btn.data("seriesname"));
    $("#editBookPublisher").val(btn.data("publisher"));
    $("#editBookEdition").val(btn.data("editiondate"));
    $("#editBookPageCount").val(btn.data("pagecount"));
    $("#editBookTranslator").val(btn.data("translator"));
    $("#editBookEditor").val(btn.data("editorname"));
    $("#editBookIllustrator").val(btn.data("illustrator"));
    $("#editBookLanguage").val(btn.data("language") || "TR");
    $("#editBookCategorySelect").val(btn.data("categoryid") || "");
    $("#editBookNewCollection").addClass("d-none").val("");

    // Kayıtlı kitap türlerini onay kutularında işaretle
    const savedGenres = (btn.data("genre") || "").toString().split(", ");
    $(".edit-book-genre-check").each(function () {
      $(this).prop("checked", savedGenres.includes($(this).val()));
    });

    new bootstrap.Modal("#editBookModal").show();
  });

  // --- 6. Kitap Bilgilerini Güncelleme ---
  $("#btnUpdateBook").click(function () {
    const formData = new FormData($("#editBookForm")[0]);
    $.ajax({
      url: "/Book/Edit",
      type: "POST",
      data: formData,
      processData: false,
      contentType: false,
      success: function (res) {
        showToast(res.message, res.success);
        if (res.success) setTimeout(() => location.reload(), 650);
      },
    });
  });

  // --- 7. Birincil Kapak Görseli Sabitleme ---
  $(".btn-pin-book-cover").click(function () {
    $.post(
      "/Book/SetPrimaryCover",
      { bookId: $(this).data("bookid"), imageId: $(this).data("imageid") },
      function (res) {
        showToast(res.message, res.success);
        if (res.success) setTimeout(() => location.reload(), 500);
      },
    );
  });

  // --- 8. Kitap Silme Onayı ve Sunucu İsteği ---
  $(".btn-delete-book").click(function () {
    $("#deleteBookId").val($(this).data("id"));
    $("#deleteBookTitle").text($(this).data("title"));
    new bootstrap.Modal("#deleteBookModal").show();
  });

  $("#btnConfirmDeleteBook").click(function () {
    $.post("/Book/Delete", { id: $("#deleteBookId").val() }, function (res) {
      showToast(res.message, res.success);
      if (res.success) setTimeout(() => location.reload(), 600);
    });
  });
});
