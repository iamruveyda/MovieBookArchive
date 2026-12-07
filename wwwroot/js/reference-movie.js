/*
- Dosya Adı: wwwroot/js/reference-movie.js
- Açıklama: Ortak film öneri havuzu yönetimi sayfasındaki (ReferenceMovie/Index)
-           AJAX tabanlı yeni referans film ekleme, düzenleme, silme, kullanıcı
-           katkılarından havuza katalog/afiş aktarma ve tablo sayfalama (pagination)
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
  initTablePagination("#refMoviesTable", "#refMoviesPagination", 20);
  initTablePagination(
    "#userContribMoviesTable",
    "#userContribMoviesPagination",
    20,
  );

  // --- 1. Öneri Havuzuna Yeni Film Kaydetme ---
  $("#btnSaveRefMovie").click(function () {
    if (!$("#createRefOriginalTitle").val().trim()) {
      showToast("Orijinal film adı zorunludur.", false);
      return;
    }

    const formData = new FormData($("#createRefMovieForm")[0]);
    $.ajax({
      url: "/ReferenceMovie/Create",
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

  // --- 2. Düzenleme Penceresini Mevcut Referans Film Verileriyle Doldurma ---
  $(document).on("click", ".btn-edit-ref-movie", function () {
    const btn = $(this);
    $("#editRefMovieId").val(btn.data("id"));
    $("#editRefPageCode").val(btn.data("pagecode") || "AUTO");
    $("#editRefSeriesNo").val(btn.data("seriesno"));
    $("#editRefReleaseYear").val(btn.data("releaseyear"));
    $("#editRefOriginalTitle").val(btn.data("originaltitle"));
    $("#editRefLocalTitle").val(btn.data("localtitle"));
    $("#editRefSeriesName").val(btn.data("seriesname"));
    $("#editRefProductionCompany").val(btn.data("productioncompany"));
    $("#editRefProductionType").val(
      (btn.data("productiontype") || "").toString(),
    );
    $("#editRefAdaptationType").val(
      (btn.data("adaptationtype") || "").toString(),
    );
    $("#editRefAdaptedBookTitle").val(btn.data("adaptedbooktitle"));
    $("#editRefAdaptedBookType").val(btn.data("adaptedbooktype"));
    $("#editRefAdaptedBookAuthor").val(btn.data("adaptedbookauthor"));

    // Kayıtlı ülke ve sinema türü etiketlerini onay kutularında işaretler
    const savedCountries = (btn.data("country") || "").toString().split(", ");
    $(".edit-ref-country-check").each(function () {
      $(this).prop("checked", savedCountries.includes($(this).val()));
    });

    const savedGenres = (btn.data("moviegenre") || "").toString().split(", ");
    $(".edit-ref-genre-check").each(function () {
      $(this).prop("checked", savedGenres.includes($(this).val()));
    });

    new bootstrap.Modal("#editRefMovieModal").show();
  });

  // --- 3. Referans Film Kaydını Güncelleme ---
  $("#btnUpdateRefMovie").click(function () {
    const formData = new FormData($("#editRefMovieForm")[0]);
    $.ajax({
      url: "/ReferenceMovie/Edit",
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

  // --- 4. Referans Film Kaydını Havuzdan Silme ---
  $(document).on("click", ".btn-delete-ref-movie", function () {
    if (
      !confirm(
        `"${$(this).data("title")}" kaydını referans havuzundan silmek istiyor musunuz?`,
      )
    ) {
      return;
    }

    $.post(
      "/ReferenceMovie/Delete",
      { id: $(this).data("id") },
      function (res) {
        showToast(res.message, res.success);
        if (res.success) setTimeout(() => location.reload(), 600);
      },
    );
  });

  // --- 5. Üye Katkısını Bağımsız Kopya Olarak Öneri Havuzuna Aktarma ---
  $(document).on("click", ".btn-import-user-movie", function () {
    $.post(
      "/ReferenceMovie/ImportFromUserMovie",
      { userMovieId: $(this).data("id") },
      function (res) {
        showToast(res.message, res.success);
        if (res.success) setTimeout(() => location.reload(), 650);
      },
    );
  });

  // --- 6. Üye Arşivindeki Afişi Mevcut Havuz Kaydına Kopyalama ---
  $(document).on("click", ".btn-copy-user-poster", function () {
    $.post(
      "/ReferenceMovie/CopyPosterToReference",
      {
        userMovieId: $(this).data("usermovieid"),
        referenceMovieId: $(this).data("refmovieid"),
      },
      function (res) {
        showToast(res.message, res.success);
        if (res.success) setTimeout(() => location.reload(), 650);
      },
    );
  });
});
