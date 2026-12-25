using System.Security.Claims;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using StokPusula.Servisler;

namespace StokPusula.Components.Ortak;

/// <summary>Giriş isteyen sayfaların ortak temeli: kimlik oturumdan okunur, adresten veya formdan alınmaz.</summary>
public abstract class KullaniciSayfasi : ComponentBase
{
    [CascadingParameter] private Task<AuthenticationState> Oturum { get; set; } = default!;
    [Inject] protected StokServisi Stok { get; set; } = default!;
    /// <summary>İşletme kimliği: patronun hesabı. Kasiyer de patronun verisiyle çalışır.</summary>
    protected string Kisi { get; private set; } = "";
    protected string HesapId { get; private set; } = "";
    protected bool Kasiyer { get; private set; }
    protected bool Hazir { get; private set; }

    protected override async Task OnInitializedAsync()
    {
        var k = (await Oturum).User;
        Kisi = k.Isletme();
        HesapId = k.FindFirstValue(ClaimTypes.NameIdentifier)!;
        Kasiyer = k.KasiyerMi();
        Stok.Yapan = k.FindFirstValue("ad") ?? "Patron";
        await Yenile();
        Hazir = true;
    }

    protected abstract Task Yenile();
}
