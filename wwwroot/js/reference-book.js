/*
- Dosya Adı: wwwroot/js/reference-book.js
- Açıklama: Ortak kitap öneri havuzu yönetimi sayfasındaki (ReferenceBook/Index)
-           AJAX tabanlı yeni referans kitap ekleme, düzenleme, silme, kullanıcı
-           katkılarından havuza baskı/kapak aktarma ve tablo sayfalama (pagination)
-           işlemlerini yönetir.
 */

$(function () {
  // --- 0. Tablo Sayfalama (Client-Side Pagination) Yardımcı Fonksiyonu ---
  function initTablePagination(
    tableSelector,
    paginationSelector,
    pageSize = 20,
  ) {
    const $table = $(tableSelector);
    const $pagination = $(paginationSelector);
    const $rows = $table.find("tbody tr");
    const totalRows = $rows.length;

    // Kayıt sayısı sayfa limitinden az veya eşitse sayfalama çubuğunu gizle
    if (totalRows <= pageSize) {
      $pagination.empty();
      return;
    }

    const totalPages = Math.ceil(totalRows / pageSize);
    let currentPage = 1;

    function renderPage(page) {
      currentPage = Math.max(1, Math.min(page, totalPages));
      const start = (currentPage - 1) * pageSize;
      const end = start + pageSize;

      $rows.hide().slice(start, end).show();

      // Sayfalama bilgisini ve sayfa numaralarını oluşturur
      let html = `
        <div class="d-flex flex-wrap justify-content-between align-items-center gap-2 mt-3 pt-2 border-top border-secondary border-opacity-25">
          <span class="text-secondary small">
            Toplam <strong>${totalRows}</strong> kayıttan <strong>${start + 1}–${Math.min(end, totalRows)}</strong> arası gösteriliyor
          </span>
          <nav>
            <ul class="pagination pagination-sm mb-0">
              <li class="page-item ${currentPage === 1 ? "disabled" : ""}">
                <button type="button" class="page-link bg-dark text-white border-secondary" data-page="${currentPage - 1}">&laquo; Önceki</button>
              </li>`;

      for (let i = 1; i <= totalPages; i++) {
        // Çok fazla sayfa varsa ilk, son ve aktif sayfa çevresini gösterir
        if (
          i === 1 ||
          i === totalPages ||
          (i >= currentPage - 2 && i <= currentPage + 2)
        ) {
          const activeClass =
            i === currentPage
              ? "bg-info text-dark fw-bold border-info"
              : "bg-dark text-white border-secondary";
          html += `
              <li class="page-item ${i === currentPage ? "active" : ""}">
                <button type="button" class="page-link ${activeClass}" data-page="${i}">${i}</button>
              </li>`;
        } else if (i === currentPage - 3 || i === currentPage + 3) {
          html += `<li class="page-item disabled"><span class="page-link bg-dark text-secondary border-secondary">...</span></li>`;
        }
      }

      html += `
              <li class="page-item ${currentPage === totalPages ? "disabled" : ""}">
                <button type="button" class="page-link bg-dark text-white border-secondary" data-page="${currentPage + 1}">Sonraki &raquo;</button>
              </li>
            </ul>
          </nav>
        </div>`;

      $pagination.html(html);
    }

    $pagination
      .off("click", "button.page-link")
      .on("click", "button.page-link", function () {
        const targetPage = parseInt($(this).data("page"));
        if (!isNaN(targetPage)) {
          renderPage(targetPage);
        }
      });

    renderPage(1);
  }

  // Öneri havuzu ve kullanıcı katkıları tabloları için 20'şerli sayfalamayı başlat
  initTablePagination("#refBooksTable", "#refBooksPagination", 20);
  initTablePagination(
    "#userContribBooksTable",
    "#userContribBooksPagination",
    20,
  );

  // --- 1. Öneri Havuzuna Yeni Kitap Kaydetme ---
  $("#btnSaveRefBook").click(function () {
    if (!$("#createRefBookLocalTitle").val().trim()) {
      showToast("Kitabın yerel adı zorunludur.", false);
      return;
    }

    const formData = new FormData($("#createRefBookForm")[0]);
    $.ajax({
      url: "/ReferenceBook/Create",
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

  // --- 2. Düzenleme Penceresini Mevcut Referans Kitap Verileriyle Doldurma ---
  $(document).on("click", ".btn-edit-ref-book", function () {
    const btn = $(this);
    $("#editRefBookId").val(btn.data("id"));
    $("#editRefBookAudience").val(btn.data("targetaudience") || "Y");
    $("#editRefBookSeriesNo").val(btn.data("seriesno"));
    $("#editRefBookAuthor").val(btn.data("authorname"));
    $("#editRefBookLocalTitle").val(btn.data("localtitle"));
    $("#editRefBookOriginalTitle").val(btn.data("originaltitle"));
    $("#editRefBookSeriesName").val(btn.data("seriesname"));
    $("#editRefBookPublisher").val(btn.data("publisher"));
    $("#editRefBookEdition").val(btn.data("editioninfo"));
    $("#editRefBookPageCount").val(btn.data("pagecount"));
    $("#editRefBookTranslator").val(btn.data("translator"));
    $("#editRefBookEditor").val(btn.data("editorname"));
    $("#editRefBookIllustrator").val(btn.data("illustrator"));
    $("#editRefBookLanguage").val(btn.data("language") || "TR");

    // Kayıtlı kitap türlerini düzenleme formundaki onay kutularında işaretler
    const savedGenres = (btn.data("bookgenre") || "").toString().split(", ");
    $(".edit-ref-book-genre-check").each(function () {
      $(this).prop("checked", savedGenres.includes($(this).val()));
    });

    new bootstrap.Modal("#editRefBookModal").show();
  });

  // --- 3. Referans Kitap Kaydını Güncelleme ---
  $("#btnUpdateRefBook").click(function () {
    const formData = new FormData($("#editRefBookForm")[0]);
    $.ajax({
      url: "/ReferenceBook/Edit",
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

  // --- 4. Referans Kitap Kaydını Havuzdan Silme ---
  $(document).on("click", ".btn-delete-ref-book", function () {
    if (
      !confirm(
        `"${$(this).data("title")}" kaydını referans havuzundan silmek istiyor musunuz?`,
      )
    ) {
      return;
    }

    $.post("/ReferenceBook/Delete", { id: $(this).data("id") }, function (res) {
      showToast(res.message, res.success);
      if (res.success) setTimeout(() => location.reload(), 600);
    });
  });

  // --- 5. Üye Katkısını Bağımsız Kopya Olarak Öneri Havuzuna Aktarma ---
  $(document).on("click", ".btn-import-user-book", function () {
    $.post(
      "/ReferenceBook/ImportFromUserBook",
      { userBookId: $(this).data("id") },
      function (res) {
        showToast(res.message, res.success);
        if (res.success) setTimeout(() => location.reload(), 650);
      },
    );
  });

  // --- 6. Üye Kütüphanesindeki Kapak Görselini Mevcut Havuz Kaydına Kopyalama ---
  $(document).on("click", ".btn-copy-user-book-cover", function () {
    $.post(
      "/ReferenceBook/CopyCoverToReference",
      {
        userBookId: $(this).data("userbookid"),
        referenceBookId: $(this).data("refbookid"),
      },
      function (res) {
        showToast(res.message, res.success);
        if (res.success) setTimeout(() => location.reload(), 650);
      },
    );
  });
});
