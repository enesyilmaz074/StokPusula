using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace StokPusula.Data;

/// <summary>Kullanıcı hesabı ve o hesaba ait hesaplama ayarları.</summary>
public class ApplicationUser : IdentityUser
{
    [MaxLength(100)] public string IsletmeAdi { get; set; } = "";
    public double HizmetA { get; set; } = 95;
    public double HizmetB { get; set; } = 90;
    public double HizmetC { get; set; } = 85;
    public int KapsamaGun { get; set; } = 30;

    /// <summary>Kasiyerde patronun kimliği, patronda boş. Bütün işletme verisi patronun kimliğine bağlıdır.</summary>
    public string? PatronId { get; set; }
    /// <summary>Kayıtlarda görünen kişi adı.</summary>
    [MaxLength(100)] public string Ad { get; set; } = "";
}
