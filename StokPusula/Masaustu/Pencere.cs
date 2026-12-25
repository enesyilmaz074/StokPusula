#if MASAUSTU
using System.Diagnostics;
using Microsoft.AspNetCore.Components.Server.Circuits;

namespace StokPusula.Masaustu;

/// <summary>Açık sayfa sayısını tutar. Yalnızca uygulama penceresi açılamayıp normal tarayıcı kullanıldığında gerekir.</summary>
public class SayfaSayaci : CircuitHandler
{
    private static int acik;
    public static DateTime SonHareket { get; private set; } = DateTime.UtcNow;
    public static bool Bos(TimeSpan sure) => Volatile.Read(ref acik) == 0 && DateTime.UtcNow - SonHareket > sure;
    public override Task OnConnectionUpAsync(Circuit c, CancellationToken t) { Interlocked.Increment(ref acik); SonHareket = DateTime.UtcNow; return Task.CompletedTask; }
    public override Task OnConnectionDownAsync(Circuit c, CancellationToken t) { Interlocked.Decrement(ref acik); SonHareket = DateTime.UtcNow; return Task.CompletedTask; }
}

/// <summary>Uygulamayı adres çubuğu olmayan kendi penceresinde açar (Windows'taki Edge altyapısıyla).</summary>
public static class Pencere
{
    private static string AdresDosyasi => Path.Combine(Servisler.VeriKlasoru.Yol, "adres.txt");

    /// <summary>Program zaten açıksa yeni pencere açıp true döner.</summary>
    public static bool ZatenAcik(out FileStream? kilit)
    {
        Directory.CreateDirectory(Servisler.VeriKlasoru.Yol);
        try { kilit = new FileStream(Path.Combine(Servisler.VeriKlasoru.Yol, "acik.kilit"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); return false; }
        catch (IOException)
        {
            kilit = null;
            if (File.Exists(AdresDosyasi)) Ac(File.ReadAllText(AdresDosyasi));
            return true;
        }
    }

    public static async Task Calistir(WebApplication app)
    {
        await app.StartAsync();
        var adres = app.Urls.First();
        await File.WriteAllTextAsync(AdresDosyasi, adres);
        var basla = Stopwatch.StartNew();
        var p = Ac(adres);
        if (p is not null)
        {
            await p.WaitForExitAsync();
            if (basla.Elapsed > TimeSpan.FromSeconds(5)) { await app.StopAsync(); return; }   // pencere kapandı
        }
        // Pencere başka bir sürece devredildi ya da normal tarayıcı açıldı: 10 dakika kimse kullanmazsa kapan.
        while (!SayfaSayaci.Bos(TimeSpan.FromMinutes(10))) await Task.Delay(TimeSpan.FromSeconds(15));
        await app.StopAsync();
    }

    private static Process? Ac(string adres)
    {
        var edge = new[]
        {
            Environment.GetEnvironmentVariable("STOKPUSULA_TARAYICI_YOLU"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), @"Microsoft\Edge\Application\msedge.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"Microsoft\Edge\Application\msedge.exe"),
        }.FirstOrDefault(File.Exists);
        if (edge is null) { Process.Start(new ProcessStartInfo(adres) { UseShellExecute = true }); return null; }
        var b = new ProcessStartInfo(edge) { UseShellExecute = false };
        foreach (var a in new[] { $"--app={adres}", $"--user-data-dir={Path.Combine(Servisler.VeriKlasoru.Yol, "Pencere")}",
                                  "--window-size=1320,860", "--no-first-run", "--no-default-browser-check", "--disable-background-mode" }) b.ArgumentList.Add(a);
        if (Environment.GetEnvironmentVariable("STOKPUSULA_TARAYICI_EK") is { } ek) foreach (var a in ek.Split(' ')) b.ArgumentList.Add(a);
        return Process.Start(b);
    }

    public static void HataYaz(Exception e)
    {
        try { File.WriteAllText(Path.Combine(Servisler.VeriKlasoru.Yol, "hata.txt"), $"{DateTime.Now}\n{e}"); } catch (IOException) { }
    }
}
#endif
