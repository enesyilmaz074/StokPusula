using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using StokPusula.Components;
using StokPusula.Components.Account;
using StokPusula.Data;
using StokPusula.Servisler;

#if MASAUSTU
if (StokPusula.Masaustu.Pencere.ZatenAcik(out var kilit)) return;
try {
var builder = WebApplication.CreateBuilder(new WebApplicationOptions { Args = args, ContentRootPath = AppContext.BaseDirectory });
builder.WebHost.UseUrls("http://127.0.0.1:0");   // yalnızca bu bilgisayardan erişilir, boş bir kapı seçilir
builder.Services.AddSingleton<Microsoft.AspNetCore.Components.Server.Circuits.CircuitHandler, StokPusula.Masaustu.SayfaSayaci>();
#else
var builder = WebApplication.CreateBuilder(args);
#endif

// Tarih ve sayılar herkes için Türkçe biçimde gösterilir.
CultureInfo.DefaultThreadCurrentCulture = CultureInfo.DefaultThreadCurrentUICulture = new CultureInfo("tr-TR");

builder.Services.AddRazorComponents().AddInteractiveServerComponents();

// Veritabanı: tek dosya (SQLite), ayrıca kurulum istemez.
builder.Services.AddDbContextFactory<ApplicationDbContext>(o => o.UseSqlite($"Data Source={VeriKlasoru.Veritabani}"));
builder.Services.AddScoped<StokServisi>();
builder.Services.AddScoped<ExcelServisi>();
builder.Services.AddScoped<KasaServisi>();
builder.Services.AddScoped<DosyaServisi>();
builder.Services.AddSingleton<EkipServisi>();
System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);   // Windows-1254 CSV

// Hesap sistemi: ASP.NET Core Identity. Şifre saklanmaz, yalnızca özeti (hash) saklanır.
builder.Services.AddCascadingAuthenticationState();
builder.Services.AddScoped<IdentityRedirectManager>();
builder.Services.AddScoped<AuthenticationStateProvider, IdentityRevalidatingAuthenticationStateProvider>();
// Kasiyer yalnızca satış ekranını açabilir, diğer bütün sayfalar patrona aittir.
builder.Services.AddAuthorization(o => o.AddPolicy(Yetki.Patron, p => p.RequireAuthenticatedUser().RequireAssertion(c => !c.User.KasiyerMi())));
builder.Services.AddAuthentication(IdentityConstants.ApplicationScheme).AddIdentityCookies();
builder.Services.AddIdentityCore<ApplicationUser>(o =>
    {
        o.User.RequireUniqueEmail = true;
        o.Password.RequiredLength = 8;
        o.Password.RequireNonAlphanumeric = false;
        o.Password.RequireUppercase = false;
        o.Lockout.MaxFailedAccessAttempts = 5;
        o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(10);
        o.Stores.SchemaVersion = IdentitySchemaVersions.Version3;
    })
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddErrorDescriber<TurkceIdentityHatalari>()
    .AddClaimsPrincipalFactory<KimlikUretici>()
    .AddSignInManager()
    .AddDefaultTokenProviders();

// Silinen ya da şifresi değişen kasiyerin oturumu en geç 1 dakikada kapanır.
builder.Services.Configure<SecurityStampValidatorOptions>(o => o.ValidationInterval = TimeSpan.FromMinutes(1));

var app = builder.Build();

VeriKlasoru.Hazirla(app.Environment.ContentRootPath);
// İlk açılışta tablolar kendiliğinden oluşur, sonraki sürümlerde güncellenir.
using (var kapsam = app.Services.CreateScope())
    kapsam.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.Migrate();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
#if !MASAUSTU
    app.UseHsts();
    app.UseHttpsRedirection();
#endif
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();

app.MapPost("/cikis", async (SignInManager<ApplicationUser> giris, IAntiforgery koruma, HttpContext istek) =>
{
    // Başka bir siteden sahte çıkış isteği gönderilmesini engeller.
    if (!await koruma.IsRequestValidAsync(istek)) return Results.BadRequest();
    await giris.SignOutAsync();
    return Results.LocalRedirect("~/");
});

const string xlsx = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
app.MapGet("/indir/sablon", (ExcelServisi e) => Results.File(e.Sablon(), xlsx, "StokPusula_Sablon.xlsx"))
    .RequireAuthorization(Yetki.Patron);
app.MapGet("/indir/siparis", async (ClaimsPrincipal kisi, ExcelServisi e) =>
    Results.File(await e.SiparisListesi(kisi.Isletme()), xlsx,
        $"Siparis_Listesi_{DateTime.Today:yyyy-MM-dd}.xlsx")).RequireAuthorization(Yetki.Patron);

#if MASAUSTU
await StokPusula.Masaustu.Pencere.Calistir(app);
} catch (Exception e) { StokPusula.Masaustu.Pencere.HataYaz(e); throw; }
finally { kilit!.Dispose(); }
#else
// BASLAT.bat ile açıldığında tarayıcıyı kendisi açar.
if (Environment.GetEnvironmentVariable("STOKPUSULA_TARAYICI") == "1")
    app.Lifetime.ApplicationStarted.Register(() => System.Diagnostics.Process.Start(
        new System.Diagnostics.ProcessStartInfo(app.Urls.First().Replace("0.0.0.0", "localhost")) { UseShellExecute = true }));

// BASLAT_TELEFON.bat: aynı ağdaki telefonların gireceği adresi yazar.
if (app.Configuration["urls"]?.Contains("0.0.0.0") == true)
    app.Lifetime.ApplicationStarted.Register(() =>
    {
        var adresler = System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces()
            .Where(a => a.OperationalStatus == System.Net.NetworkInformation.OperationalStatus.Up)
            .Select(a => a.GetIPProperties()).Where(p => p.GatewayAddresses.Any(g => g.Address.GetAddressBytes().Any(b => b != 0)))
            .SelectMany(p => p.UnicastAddresses).Select(u => u.Address)
            .Where(a => a.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork).Distinct().ToList();
        Console.WriteLine("\n==================================================");
        Console.WriteLine(adresler.Count == 0 ? " Ag baglantisi bulunamadi. Wi-Fi'a baglan ve yeniden ac." : " TELEFONA YAZILACAK ADRES:");
        foreach (var a in adresler) Console.WriteLine($"\n     {a}\n");
        Console.WriteLine("==================================================\n");
    });

app.Run();
#endif
