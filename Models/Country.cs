/*
 * Dosya Adı: Models/Country.cs
 * Açıklama: Kayıt, profil ve film yapım ülkesi seçimlerinde kullanılan standart
 *           ülke adlarını ve uluslararası ülke kodlarını tutan sözlük varlığıdır.
 */

using System;
using System.Collections.Generic;

namespace MovieBookArchive.Models;

public partial class Country
{
    public int Id { get; set; }

    public string Name { get; set; } = null!;

    public string Code { get; set; } = null!;
}