/*
 * Dosya Adı: Models/Role.cs
 * Açıklama: Yetkilendirme katmanındaki sistem rollerini (Admin, Editor, Member)
 *           ve bu rollere bağlı kullanıcı listesini tanımlayan varlık sınıfıdır.
 */

using System;
using System.Collections.Generic;

namespace MovieBookArchive.Models;

public partial class Role
{
    public int Id { get; set; }

    public string RoleName { get; set; } = null!;

    public virtual ICollection<User> Users { get; set; } = new List<User>();
}