/*
 * Dosya Adı: wwwroot/js/journal-editor.js
 * Açıklama: Film ve kitap ajandası düzenleme sayfalarında (Movie/EditJournal ve
 *           Book/EditJournal) ortak kullanılan sürüklenebilir 5 yıldızlı puanlama,
 *           zengin metin editörü, dinamik replik/alıntı/karakter satırları ve
 *           Google Haritalar yönlendirme işlevlerini yönetir.
 */

$(function () {
  // Sayfadaki tüm Bootstrap bilgi ipuçlarını (Tooltip) etkinleştirir
  document
    .querySelectorAll('[data-bs-toggle="tooltip"]')
    .forEach((el) => new bootstrap.Tooltip(el));

  // Kullanıcı girdilerini DOM'a basmadan önce XSS saldırılarına karşı kaçış karakterlerine dönüştürür
  function escapeHtml(str) {
    return $("<div>")
      .text(str || "")
      .html();
  }

  // --- 1. Sürüklenebilir 5 Yıldızlı Puanlama Sistemi ---
  const isBookPage = $("#bookJournalForm").length > 0;
  const avgTargetSelector = isBookPage
    ? "#editBookLiveAverage"
    : "#editLiveAverage";

  // Verilen puana göre tam, yarım veya boş Font Awesome yıldız ikonlarını çizer
  function renderStars($bar, score) {
    const val = parseFloat(score) || 0;
    $bar.find(".star-slot").each(function () {
      const idx = parseInt($(this).data("index"));
      if (val >= idx) {
        $(this).html('<i class="fa-solid fa-star text-warning"></i>');
      } else if (val >= idx - 0.5) {
        $(this).html(
          '<i class="fa-solid fa-star-half-stroke text-warning"></i>',
        );
      } else {
        $(this).html('<i class="fa-regular fa-star text-secondary"></i>');
      }
    });
  }

  // Puan girilmiş tüm kriterlerin aritmetik ortalamasını canlı hesaplayıp başlığa yazar
  function recalculateOverall() {
    let sum = 0;
    let count = 0;
    $(".criteria-score-input").each(function () {
      const raw = $(this).val().trim();
      const v = parseFloat(raw);
      if (raw !== "" && !isNaN(v) && v > 0) {
        sum += v;
        count++;
      }
    });
    $(avgTargetSelector).text(
      count > 0 ? `${(sum / count).toFixed(1)} / 5.0` : "Henüz puanlanmadı",
    );
  }

  // Fare imlecinin çubuk üzerindeki yatay konumunu (X) 0.5 adımlı puana (0.0 - 5.0) çevirir
  function computeScoreFromPointer($bar, clientX) {
    const rect = $bar[0].getBoundingClientRect();
    const relX = clientX - rect.left;
    if (relX <= 4) return 0;
    const ratio = Math.max(0, Math.min(1, relX / rect.width));
    return Math.round(ratio * 10) / 2;
  }

  // Hesaplanan puanı gizli form alanına, metin etiketine ve yıldız görünümüne uygular
  function applyBarScore($bar, score) {
    const $wrap = $bar.parent();
    const $input = $wrap.find(".criteria-score-input");
    const $text = $wrap.find(".criteria-val-text");
    if (score > 0) {
      const formatted = score.toFixed(1);
      $input.val(formatted);
      $text.text(formatted);
    } else {
      $input.val("");
      $text.text("");
    }
    renderStars($bar, score);
    recalculateOverall();
  }

  // Sayfa ilk yüklendiğinde mevcut veritabanı puanlarını yıldızlara yansıtır
  $(".star-drag-bar").each(function () {
    renderStars($(this), $(this).data("score"));
  });

  let activeDragBar = null; // O an fare ile sürüklenen puan çubuğu referansı

  // Tıklama anında puanı ayarlar; aynı puana tekrar tıklanırsa puanı sıfırlar
  $(document).on("mousedown", ".star-drag-bar", function (e) {
    e.preventDefault();
    activeDragBar = $(this);
    const score = computeScoreFromPointer(activeDragBar, e.clientX);
    const current =
      parseFloat(activeDragBar.parent().find(".criteria-score-input").val()) ||
      0;
    applyBarScore(activeDragBar, current === score ? 0 : score);
  });

  // Fare basılı tutularak sürüklenirken puanı kesintisiz günceller
  $(document).on("mousemove", function (e) {
    if (!activeDragBar) return;
    const score = computeScoreFromPointer(activeDragBar, e.clientX);
    applyBarScore(activeDragBar, score);
  });

  $(document).on("mouseup", function () {
    activeDragBar = null;
  });

  // --- 2. Zengin Metin Editörü Araç Çubuğu ---
  // Kalın, italik, liste vb. biçimlendirme komutlarını seçili metne uygular
  $(".rich-cmd-btn").click(function () {
    const cmd = $(this).data("cmd");
    const val = $(this).data("val") || null;
    const $editor = isBookPage
      ? $("#bookReviewRichEditor")
      : $("#reviewRichEditor");
    $editor.focus();
    document.execCommand(cmd, false, val);
  });

  // --- 3. Film Ajandası Özel Etkileşimleri ---
  if ($("#movieJournalForm").length > 0) {
    // Rakam olarak girilen sahne süresini otomatik ss:dd:sn (veya dd:sn) biçimine çevirir
    function formatTimestampValue(raw) {
      const digits = (raw || "").replace(/\D/g, "").slice(0, 6);
      if (!digits) return "";
      if (digits.length <= 2) return digits;
      if (digits.length <= 4)
        return digits.slice(0, digits.length - 2) + ":" + digits.slice(-2);
      return (
        digits.slice(0, digits.length - 4) +
        ":" +
        digits.slice(-4, -2) +
        ":" +
        digits.slice(-2)
      );
    }

    $(document).on("input", ".q-time", function () {
      const digits = $(this).val().replace(/\D/g, "").slice(0, 6);
      $(this).val(formatTimestampValue(digits));
    });

    // Gizli alandaki JSON dizisini ayrıştırır; eski düz metin kayıtlarıyla geriye dönük uyumludur
    function parseInitialMovieQuotes() {
      const raw = $("#memorableQuoteJsonInput").val();
      if (!raw) return [];
      try {
        const parsed = JSON.parse(raw);
        if (Array.isArray(parsed)) return parsed;
      } catch {
        return [{ type: "QUOTE", text: raw, speaker: "", time: "" }];
      }
      return [];
    }

    // Replik veya sahne notu için dinamik form satırı oluşturup kapsayıcıya ekler
    function addMovieQuoteRow(
      data = { type: "QUOTE", text: "", speaker: "", time: "" },
    ) {
      const $row = $(`
                <div class="row g-2 align-items-center quote-entry-row p-2 rounded border border-secondary border-opacity-25" style="background: #121316;">
                    <div class="col-auto">
                        <select class="form-select form-select-sm q-type journal-focus" style="width: 112px;">
                            <option value="QUOTE" ${data.type === "QUOTE" ? "selected" : ""}>Replik</option>
                            <option value="SCENE" ${data.type === "SCENE" ? "selected" : ""}>Sahne</option>
                        </select>
                    </div>
                    <div class="col">
                        <input type="text" class="form-control form-control-sm q-text journal-focus" value="${escapeHtml(data.text)}" placeholder="Replik veya sahne açıklaması..." />
                    </div>
                    <div class="col-md-3">
                        <input type="text" class="form-control form-control-sm q-speaker journal-focus" value="${escapeHtml(data.speaker)}" placeholder="Karakter / Kişi" />
                    </div>
                    <div class="col-auto">
                        <div class="input-group input-group-sm" style="min-width: 132px; width: 132px;" title="Sahne zamanı (Örn: 14512 yazınca 1:45:12 olur)">
                            <span class="input-group-text bg-dark border-secondary text-secondary px-2"><i class="bi bi-clock"></i></span>
                            <input type="text" inputmode="numeric" maxlength="8"
                                   class="form-control text-center q-time journal-focus px-1"
                                   value="${escapeHtml(data.time)}"
                                   placeholder="ss:dd:sn" />
                        </div>
                    </div>
                    <div class="col-auto">
                        <button type="button" class="btn btn-outline-danger btn-sm btn-remove-quote" title="Satırı Sil">
                            <i class="bi bi-trash"></i>
                        </button>
                    </div>
                </div>
            `);
      $("#quoteRowsContainer").append($row);
    }

    const existingQuotes = parseInitialMovieQuotes();
    if (existingQuotes.length > 0) {
      existingQuotes.forEach((q) => addMovieQuoteRow(q));
    } else {
      addMovieQuoteRow();
    }

    $("#btnAddQuoteRow").click(function () {
      addMovieQuoteRow();
    });

    // Satır silindiğinde en az bir boş giriş satırının kalmasını garantiler
    $(document).on("click", ".btn-remove-quote", function () {
      $(this).closest(".quote-entry-row").remove();
      if ($("#quoteRowsContainer .quote-entry-row").length === 0)
        addMovieQuoteRow();
    });

    // Girilen adres veya mekân adını doğrudan Google Haritalar aramasında yeni sekmede açar
    $("#btnOpenGoogleMaps").click(function () {
      const addr =
        $("#locationAddressInput").val().trim() ||
        $("#watchedPlaceNoteInput").val().trim() ||
        $("#watchedPlaceTypeSelect").val().trim();
      if (!addr) {
        showToast("Önce konum veya mekân adı yazın.", false);
        return;
      }
      if (addr.startsWith("http://") || addr.startsWith("https://")) {
        window.open(addr, "_blank");
      } else {
        window.open(
          `https://www.google.com/maps/search/?api=1&query=${encodeURIComponent(addr)}`,
          "_blank",
        );
      }
    });

    // Form gönderilmeden hemen önce dinamik satırları JSON dizisine ve zengin metni gizli input'a aktarır
    $("#movieJournalForm").on("submit", function () {
      const items = [];
      $("#quoteRowsContainer .quote-entry-row").each(function () {
        const type = $(this).find(".q-type").val();
        const text = $(this).find(".q-text").val().trim();
        const speaker = $(this).find(".q-speaker").val().trim();
        const time = formatTimestampValue($(this).find(".q-time").val().trim());
        if (text) items.push({ type, text, speaker, time });
      });
      $("#memorableQuoteJsonInput").val(
        items.length ? JSON.stringify(items) : "",
      );

      const htmlContent = $("#reviewRichEditor").html().trim();
      $("#personalReviewHidden").val(htmlContent === "<br>" ? "" : htmlContent);
    });
  }

  // --- 4. Kitap Ajandası Özel Etkileşimleri ---
  if (isBookPage) {
    // Favori karakter JSON verisini ayrıştırır
    function parseInitialCharacters() {
      const raw = $("#favoriteCharacterJsonInput").val();
      if (!raw) return [];
      try {
        const parsed = JSON.parse(raw);
        if (Array.isArray(parsed)) return parsed;
      } catch {
        return [{ name: raw, reason: "" }];
      }
      return [];
    }

    // Favori karakter ve nedeni için dinamik satır ekler
    function addCharacterRow(data = { name: "", reason: "" }) {
      const $row = $(`
                <div class="row g-2 align-items-center char-entry-row p-2 rounded border border-secondary border-opacity-25" style="background: #121316;">
                    <div class="col-md-4">
                        <input type="text" class="form-control form-control-sm c-name journal-focus" value="${escapeHtml(data.name)}" placeholder="Karakter adı..." />
                    </div>
                    <div class="col">
                        <input type="text" class="form-control form-control-sm c-reason journal-focus" value="${escapeHtml(data.reason)}" placeholder="Neden favoriniz? (Gelişimi, replikleri, duruşu...)" />
                    </div>
                    <div class="col-auto">
                        <button type="button" class="btn btn-outline-danger btn-sm btn-remove-char" title="Karakteri Sil">
                            <i class="bi bi-trash"></i>
                        </button>
                    </div>
                </div>
            `);
      $("#characterRowsContainer").append($row);
    }

    const existingChars = parseInitialCharacters();
    if (existingChars.length > 0) {
      existingChars.forEach((c) => addCharacterRow(c));
    } else {
      addCharacterRow();
    }

    $("#btnAddCharacterRow").click(function () {
      addCharacterRow();
    });

    $(document).on("click", ".btn-remove-char", function () {
      $(this).closest(".char-entry-row").remove();
      if ($("#characterRowsContainer .char-entry-row").length === 0)
        addCharacterRow();
    });

    // Kitap alıntısı, bölüm veya okur notu JSON verisini ayrıştırır
    function parseInitialBookQuotes() {
      const raw = $("#bookQuoteJsonInput").val();
      if (!raw) return [];
      try {
        const parsed = JSON.parse(raw);
        if (Array.isArray(parsed)) return parsed;
      } catch {
        return [{ type: "QUOTE", text: raw, speaker: "", page: "" }];
      }
      return [];
    }

    // Sayfa numaralı alıntı/bölüm/not satırı oluşturur
    function addBookQuoteRow(
      data = { type: "QUOTE", text: "", speaker: "", page: "" },
    ) {
      const $row = $(`
                <div class="row g-2 align-items-center bquote-entry-row p-2 rounded border border-secondary border-opacity-25" style="background: #121316;">
                    <div class="col-auto">
                        <select class="form-select form-select-sm bq-type journal-focus" style="width: 128px;">
                            <option value="QUOTE" ${data.type === "QUOTE" ? "selected" : ""}>Alıntı</option>
                            <option value="SECTION" ${data.type === "SECTION" ? "selected" : ""}>Bölüm</option>
                            <option value="NOTE" ${data.type === "NOTE" ? "selected" : ""}>Kendi Notum</option>
                        </select>
                    </div>
                    <div class="col">
                        <input type="text" class="form-control form-control-sm bq-text journal-focus" value="${escapeHtml(data.text)}" placeholder="Alıntı metni, bölüm başlığı veya notunuz..." />
                    </div>
                    <div class="col-md-3">
                        <input type="text" class="form-control form-control-sm bq-speaker journal-focus" value="${escapeHtml(data.speaker)}" placeholder="Karakter / Kim söylüyor" />
                    </div>
                    <div class="col-auto">
                        <div class="input-group input-group-sm" style="min-width: 112px; width: 112px;" title="Sayfa numarası">
                            <span class="input-group-text bg-dark border-secondary text-secondary px-2">s.</span>
                            <input type="text" inputmode="numeric" maxlength="5"
                                   class="form-control text-center bq-page journal-focus px-1"
                                   value="${escapeHtml(data.page)}"
                                   placeholder="Sayfa" />
                        </div>
                    </div>
                    <div class="col-auto">
                        <button type="button" class="btn btn-outline-danger btn-sm btn-remove-bquote" title="Satırı Sil">
                            <i class="bi bi-trash"></i>
                        </button>
                    </div>
                </div>
            `);
      $("#bookQuoteRowsContainer").append($row);
    }

    // Sayfa numarası alanına yalnızca rakam girilmesini sağlar
    $(document).on("input", ".bq-page", function () {
      $(this).val($(this).val().replace(/\D/g, ""));
    });

    const existingBookQuotes = parseInitialBookQuotes();
    if (existingBookQuotes.length > 0) {
      existingBookQuotes.forEach((q) => addBookQuoteRow(q));
    } else {
      addBookQuoteRow();
    }

    $("#btnAddBookQuoteRow").click(function () {
      addBookQuoteRow();
    });

    $(document).on("click", ".btn-remove-bquote", function () {
      $(this).closest(".bquote-entry-row").remove();
      if ($("#bookQuoteRowsContainer .bquote-entry-row").length === 0)
        addBookQuoteRow();
    });

    // Form gönderilirken favori karakterleri ve alıntıları JSON formatına dönüştürür
    $("#bookJournalForm").on("submit", function () {
      const chars = [];
      $("#characterRowsContainer .char-entry-row").each(function () {
        const name = $(this).find(".c-name").val().trim();
        const reason = $(this).find(".c-reason").val().trim();
        if (name) chars.push({ name, reason });
      });
      $("#favoriteCharacterJsonInput").val(
        chars.length ? JSON.stringify(chars) : "",
      );

      const quotes = [];
      $("#bookQuoteRowsContainer .bquote-entry-row").each(function () {
        const type = $(this).find(".bq-type").val();
        const text = $(this).find(".bq-text").val().trim();
        const speaker = $(this).find(".bq-speaker").val().trim();
        const page = $(this).find(".bq-page").val().trim();
        if (text) quotes.push({ type, text, speaker, page });
      });
      $("#bookQuoteJsonInput").val(quotes.length ? JSON.stringify(quotes) : "");

      const htmlContent = $("#bookReviewRichEditor").html().trim();
      $("#bookPersonalReviewHidden").val(
        htmlContent === "<br>" ? "" : htmlContent,
      );
    });
  }
});
