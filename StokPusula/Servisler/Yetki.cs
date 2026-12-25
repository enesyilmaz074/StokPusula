using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using StokPusula.Data;

namespace StokPusula.Servisler;

public static class Yetki
{
    public const string Patron = "Patron", IsletmeBilgisi = "isletme", RolBilgisi = "rol", Kasiyer = "Kasiyer";

    /// <summary>Verisi görülecek işletme. Kasiyerde patronun kimliğidir.</summary>
    public static string Isletme(this ClaimsPrincipal k) => k.FindFirstValue(IsletmeBilgisi) ?? k.FindFirstValue(ClaimTypes.NameIdentifier)!;
    public static bool KasiyerMi(this ClaimsPrincipal k) => k.HasClaim(RolBilgisi, Kasiyer);
}

/// <summary>Girişte işletme ve rol bilgisini oturuma ekler.</summary>
public class KimlikUretici(UserManager<ApplicationUser> u, IOptions<IdentityOptions> o) : UserClaimsPrincipalFactory<ApplicationUser>(u, o)
{
    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(ApplicationUser k)
    {
        var kimlik = await base.GenerateClaimsAsync(k);
        kimlik.AddClaim(new(Yetki.IsletmeBilgisi, k.PatronId ?? k.Id));
        kimlik.AddClaim(new(Yetki.RolBilgisi, k.PatronId is null ? Yetki.Patron : Yetki.Kasiyer));
        kimlik.AddClaim(new("ad", k.Ad != "" ? k.Ad : k.PatronId is null ? "Patron" : k.Email ?? ""));
        return kimlik;
    }
}

public record Calisan(string Id, string Ad, string Eposta);

/// <summary>Patronun kasiyer hesaplarını yönetmesi.</summary>
public class EkipServisi(IServiceScopeFactory kapsamlar)
{
    private async Task<T> Calistir<T>(Func<UserManager<ApplicationUser>, Task<T>> is_)
    {
        await using var k = kapsamlar.CreateAsyncScope();
        return await is_(k.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>());
    }
    private static string? Hata(IdentityResult s) => s.Succeeded ? null : string.Join(" ", s.Errors.Select(e => e.Description).Distinct());

    public Task<List<Calisan>> Getir(string patron) => Calistir(u => u.Users.Where(x => x.PatronId == patron)
        .OrderBy(x => x.Ad).Select(x => new Calisan(x.Id, x.Ad, x.Email!)).ToListAsync());

    public Task<string?> Ekle(string patron, string ad, string eposta, string sifre) => Calistir(async u =>
    {
        ad = ad.Trim(); eposta = eposta.Trim();
        if (ad is "" or { Length: > 100 }) return "Kasiyerin adını yaz.";
        if (!new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(eposta)) return "Geçerli bir e-posta yaz.";
        return Hata(await u.CreateAsync(new ApplicationUser { UserName = eposta, Email = eposta, Ad = ad, PatronId = patron }, sifre));
    });

    public Task<string?> SifreYenile(string patron, string id, string sifre) => Calistir(async u =>
    {
        var k = await u.Users.SingleOrDefaultAsync(x => x.Id == id && x.PatronId == patron);
        if (k is null) return "Kasiyer bulunamadı.";
        return Hata(await u.ResetPasswordAsync(k, await u.GeneratePasswordResetTokenAsync(k), sifre));
    });

    public Task<string?> Sil(string patron, string id) => Calistir(async u =>
    {
        var k = await u.Users.SingleOrDefaultAsync(x => x.Id == id && x.PatronId == patron);
        return k is null ? null : Hata(await u.DeleteAsync(k));
    });

    public Task<string?> KendiSifresi(string id, string eski, string yeni) => Calistir(async u =>
    {
        var k = await u.FindByIdAsync(id);
        if (k is null) return "Hesap bulunamadı.";
        var s = await u.ChangePasswordAsync(k, eski, yeni);
        return Hata(s);
    });
}
