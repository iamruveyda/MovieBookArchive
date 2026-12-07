/*
- Dosya Adı: wwwroot/js/movie-catalog.js
- Açıklama: Kişisel film kataloğu sayfasındaki (Movie/Index) ülke/tür canlı filtreleme,
-           ortak film öneri havuzundan anlık otomatik tamamlama (autocomplete),
-           AJAX tabanlı film ekleme/düzenleme/silme, çoklu afiş yönetimi,
-           çift uçlu yapım yılı aralığı kaydırıcısı ve modal sıfırlama işlemlerini yönetir.
 */

$(function () {
  // --- 1. Ekleme Penceresi Kapandığında Formu Sıfırlama ---
  // İptal, X veya pencere dışına tıklandığında form verilerini, etiketleri ve arama filtrelerini temizler
  $("#createMovieModal").on("hidden.bs.modal", function () {
    const form = $("#createMovieForm")[0];
    if (form) form.reset();

    $("#createMovieNewCollection").addClass("d-none").val("");
    $("#movieSuggestionBox").addClass("d-none").empty();
    $(
      '#createCountryPills input[type="checkbox"], #createGenrePills input[type="checkbox"]',
    ).prop("checked", false);
    $("#filterCreateCountries, #filterCreateGenres").val("");
    $(".country-pill-item, .genre-pill-item").show();
  });

  // --- 2. Ülke ve Sinema Türü Etiketlerinde Anlık Arama Filtresi ---
  $("#filterCreateCountries").on("input", function () {
    const q = $(this).val().toLowerCase().trim();
    $(".country-pill-item").each(function () {
      $(this).toggle($(this).data("search").includes(q));
    });
  });

  $("#filterCreateGenres").on("input", function () {
    const q = $(this).val().toLowerCase().trim();
    $(".genre-pill-item").each(function () {
      $(this).toggle($(this).data("search").includes(q));
    });
  });

  // --- 3. Ortak Film Öneri Havuzundan Anlık Tamamlama Önerileri ---
  let searchTimer; // Gecikmeli arama (debounce) zamanlayıcısı
  $("#createMovieOriginalTitle").on("input", function () {
    clearTimeout(searchTimer);
    const q = $(this).val().trim();
    const $box = $("#movieSuggestionBox");

    if (q.length < 2) {
      $box.addClass("d-none").empty();
      return;
    }

    // Kullanıcı yazmayı bıraktıktan 250 ms sonra öneri havuzunu sorgular
    searchTimer = setTimeout(function () {
      $.get("/Movie/SearchSuggestions", { q: q }, function (items) {
        $box.empty();
        if (!items || !items.length) {
          $box.addClass("d-none");
          return;
        }

        $box.append(
          '<div class="list-group-item bg-dark text-movie-accent small fw-bold py-1">Bunu mu eklemek istemiştiniz?</div>',
        );

        items.forEach((item) => {
          const btn = $(`
                        <button type="button" class="list-group-item list-group-item-action bg-dark text-white small py-2">
                            <strong>${item.originalTitle}</strong> ${item.releaseYear ? "(" + item.releaseYear + ")" : ""}
                            <span class="text-secondary d-block" style="font-size:0.72rem;">
                                ${item.localTitle || ""} • ${item.movieGenre || ""} • ${item.country || ""}
                            </span>
                        </button>
                    `);

          // Seçilen filmin tüm künye, uyarlama, ülke ve tür verilerini forma aktarır
          btn.click(function () {
            $("#createMovieOriginalTitle").val(item.originalTitle);
            $("#createMovieLocalTitle").val(item.localTitle);
            $("#createMovieSeriesName").val(item.seriesName);
            $("#createMovieSeriesNo").val(item.seriesNo);
            $("#createMovieReleaseYear").val(item.releaseYear);
            $("#createMovieCompany").val(item.productionCompany);
            $("#createMoviePageCode").val(item.pageCode || "AUTO");
            $("#createMovieProductionType").val(item.productionType || "");

            // Eski çizgi roman uyarlama alt kodlarını (M, DC) tek CS kodunda birleştirir
            let adapt = item.adaptationType || "";
            if (["M", "DC", "CS"].includes(adapt.toUpperCase())) {
              adapt = "CS";
            }
            $("#createAdaptationType").val(adapt);

            $("#createAdaptedBookTitle").val(item.adaptedBookTitle);
            $("#createAdaptedBookAuthor").val(item.adaptedBookAuthor);
            $("#createAdaptedBookType").val(item.adaptedBookType || "");

            // Eşleşen ülke ve sinema türü onay kutularını işaretler
            const cList = (item.country || "").split(", ");
            $('#createCountryPills input[type="checkbox"]').each(function () {
              $(this).prop("checked", cList.includes($(this).val()));
            });

            const gList = (item.movieGenre || "").split(", ");
            $('#createGenrePills input[type="checkbox"]').each(function () {
              $(this).prop("checked", gList.includes($(this).val()));
            });

            $box.addClass("d-none").empty();
            showToast("Bilgiler otomatik dolduruldu!", true);
          });

          $box.append(btn);
        });

        $box.removeClass("d-none");
      });
    }, 250);
  });

  // --- 4. Birincil Afiş Sabitleme ---
  $(".btn-pin-movie-poster").click(function (e) {
    e.stopPropagation();
    $.post(
      "/Movie/SetPrimaryPoster",
      {
        movieId: $(this).data("movieid"),
        imageId: $(this).data("imageid"),
      },
      function (res) {
        showToast(res.message, res.success);
        if (res.success) setTimeout(() => location.reload(), 500);
      },
    );
  });

  // --- 5. Yeni Film Kaydetme (AJAX Multipart FormData) ---
  $("#btnSaveMovie").click(function () {
    if (!$("#createMovieOriginalTitle").val().trim()) {
      showToast("Orijinal film adı zorunludur.", false);
      return;
    }

    const formData = new FormData($("#createMovieForm")[0]);
    $.ajax({
      url: "/Movie/Create",
      type: "POST",
      data: formData,
      processData: false,
      contentType: false,
      success: function (res) {
        showToast(res.message, res.success);
        if (res.success) setTimeout(() => location.reload(), 650);
      },
      error: function (xhr) {
        showToast("Sunucu hatası: " + xhr.status, false);
      },
    });
  });

  // --- 6. Düzenleme Penceresini Mevcut Film ve Afiş Verileriyle Doldurma ---
  $(".btn-edit-movie").click(function () {
    const btn = $(this);
    const movieId = btn.data("id");
    $("#editMovieId").val(movieId);
    $("#editMoviePageCode").val(btn.data("pagecode") || "AUTO");
    $("#editMovieSeriesNo").val(btn.data("seriesno"));
    $("#editMovieReleaseYear").val(btn.data("releaseyear"));
    $("#editMovieOriginalTitle").val(btn.data("originaltitle"));
    $("#editMovieLocalTitle").val(btn.data("localtitle"));
    $("#editMovieSeriesName").val(btn.data("seriesname"));
    $("#editMovieProductionCompany").val(btn.data("productioncompany"));
    $("#editMovieProductionType").val(
      (btn.data("productiontype") || "").toString(),
    );

    let editAdapt = (btn.data("adaptationtype") || "").toString();
    if (["M", "DC", "CS"].includes(editAdapt.toUpperCase())) editAdapt = "CS";
    $("#editMovieAdaptationType").val(editAdapt);

    $("#editAdaptedBookTitle").val(btn.data("adaptedbooktitle"));
    $("#editAdaptedBookType").val(btn.data("adaptedbooktype"));
    $("#editAdaptedBookAuthor").val(btn.data("adaptedbookauthor"));
    $("#editMovieCategorySelect").val(btn.data("categoryid") || "");

    const savedCountries = (btn.data("country") || "").toString().split(", ");
    $(".edit-country-check").each(function () {
      $(this).prop("checked", savedCountries.includes($(this).val()));
    });

    const savedGenres = (btn.data("moviegenre") || "").toString().split(", ");
    $(".edit-genre-check").each(function () {
      $(this).prop("checked", savedGenres.includes($(this).val()));
    });

    // Kart üzerindeki kayıtlı tüm afişleri küçük önizleme ve silme butonuyla listeler
    const $posterContainer = $("#editExistingPosters").empty();
    const coverImg = btn.data("coverimage");
    const $cardImages = btn.closest(".media-card").find(".poster-wrapper img");

    if ($cardImages.length > 0) {
      $cardImages.each(function () {
        const src = $(this).attr("src");
        const imgId =
          $(this).siblings(".btn-pin-movie-poster").data("imageid") || 0;
        $posterContainer.append(`
                    <div class="position-relative" style="width: 56px; height: 80px;">
                        <img src="${src}" class="w-100 h-100 rounded object-fit-cover border border-secondary" />
                        <button type="button" class="btn btn-danger btn-sm position-absolute top-0 end-0 p-0 px-1 btn-remove-existing-poster"
                                data-movieid="${movieId}" data-imageid="${imgId}"
                                style="font-size:0.7rem; line-height:1.2;">&times;</button>
                    </div>
                `);
      });
    } else if (coverImg) {
      $posterContainer.append(`
                <div class="position-relative" style="width: 56px; height: 80px;">
                    <img src="${coverImg}" class="w-100 h-100 rounded object-fit-cover border border-secondary" />
                    <button type="button" class="btn btn-danger btn-sm position-absolute top-0 end-0 p-0 px-1 btn-remove-existing-poster"
                            data-movieid="${movieId}" data-imageid="0"
                            style="font-size:0.7rem; line-height:1.2;">&times;</button>
                </div>
            `);
    } else {
      $posterContainer.html(
        '<span class="text-secondary small">Kayıtlı afiş bulunmuyor.</span>',
      );
    }

    new bootstrap.Modal("#editMovieModal").show();
  });

  // --- 7. Tekil Afiş Silme İşlemi ---
  $(document).on("click", ".btn-remove-existing-poster", function () {
    const $box = $(this).closest(".position-relative");
    $.post(
      "/Movie/DeletePoster",
      {
        movieId: $(this).data("movieid"),
        imageId: $(this).data("imageid"),
      },
      function (res) {
        showToast(res.message, res.success);
        if (res.success) $box.remove();
      },
    );
  });

  // --- 8. Film Bilgilerini Güncelleme ---
  $("#btnUpdateMovie").click(function () {
    const formData = new FormData($("#editMovieForm")[0]);
    $.ajax({
      url: "/Movie/Edit",
      type: "POST",
      data: formData,
      processData: false,
      contentType: false,
      success: function (res) {
        showToast(res.message, res.success);
        if (res.success) setTimeout(() => location.reload(), 650);
      },
      error: function (xhr) {
        showToast("Sunucu hatası: " + xhr.status, false);
      },
    });
  });

  // --- 9. Film Silme Onay Penceresi ve Sunucu İsteği ---
  $(".btn-delete-movie").click(function () {
    $("#deleteMovieId").val($(this).data("id"));
    $("#deleteMovieTitle").text($(this).data("title"));
    new bootstrap.Modal("#deleteMovieModal").show();
  });

  $("#btnConfirmDeleteMovie").click(function () {
    $.post("/Movie/Delete", { id: $("#deleteMovieId").val() }, function (res) {
      showToast(res.message, res.success);
      if (res.success) setTimeout(() => location.reload(), 650);
    });
  });

  // --- 10. Koleksiyon Seçiminde "+ Yeni Koleksiyon Oluştur" Dinamik Giriş Kutusu ---
  $("#createMovieCategorySelect").change(function () {
    const isNew = $(this).val() === "-1";
    $("#createMovieNewCollection").toggleClass("d-none", !isNew).val("");
    if (isNew) $("#createMovieNewCollection").focus();
  });

  $("#editMovieCategorySelect").change(function () {
    const isNew = $(this).val() === "-1";
    $("#editMovieNewCollection").toggleClass("d-none", !isNew).val("");
    if (isNew) $("#editMovieNewCollection").focus();
  });

  // --- 11. 1888 - 2050 Çift Uçlu Yapım Yılı Aralığı Kaydırıcısı Senkronizasyonu ---
  // Alt sınır üst sınırı geçerse değerleri otomatik yer değiştirir ve etiketleri eşitler
  function syncMovieYearRange(fromVal, toVal) {
    let f = Math.max(1888, Math.min(2050, parseInt(fromVal) || 1888));
    let t = Math.max(1888, Math.min(2050, parseInt(toVal) || 2050));
    if (f > t) [f, t] = [t, f];
    $("#movieYearFromSlider, #movieYearFromInput").val(f);
    $("#movieYearToSlider, #movieYearToInput").val(t);
    $("#movieYearRangeLabel").text(`${f} – ${t}`);
  }

  $("#movieYearFromSlider, #movieYearToSlider").on("input", function () {
    syncMovieYearRange(
      $("#movieYearFromSlider").val(),
      $("#movieYearToSlider").val(),
    );
  });

  $("#movieYearFromInput, #movieYearToInput").on("change", function () {
    syncMovieYearRange(
      $("#movieYearFromInput").val(),
      $("#movieYearToInput").val(),
    );
  });
});
