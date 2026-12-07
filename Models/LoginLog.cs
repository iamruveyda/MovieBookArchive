/*
 * Dosya Adı: Models/LoginLog.cs
 * Açıklama: Kullanıcıların sisteme başarılı oturum açma zamanlarını kaydederek
 *           Yönetici Analiz Panelindeki aktiflik metriklerini besleyen varlık sınıfıdır.
 */

using System;
using System.Collections.Generic;

namespace MovieBookArchive.Models;

public partial class LoginLog
{
    public int Id { get; set; }

    public int UserId { get; set; }

    public DateTime LoginAt { get; set; }

    public virtual User User { get; set; } = null!;
}