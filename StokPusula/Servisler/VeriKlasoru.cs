using Microsoft.Data.Sqlite;

namespace StokPusula.Servisler;

/// <summary>
/// Veritabanı program klasöründe değil, kullanıcının Windows profilinde durur (AppData\Local\StokPusula).
/// Böylece program güncellenince ya da klasörü silinince veri kaybolmaz.
/// </summary>
public static class VeriKlasoru
{
    private const int YedekSayisi = 14;
    public static string Yol { get; } = Environment.GetEnvironmentVariable("STOKPUSULA_VERI")
        ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.Create), "StokPusula");
    public static string Veritabani => Path.Combine(Yol, "stokpusula.db");

    /// <summary>Eski sürümün verisini taşır (eskisi silinmez) ve günde bir yedek alır.</summary>
    public static void Hazirla(string programKlasoru)
    {
        Directory.CreateDirectory(Yol);
        var eski = Path.Combine(programKlasoru, "Data", "stokpusula.db");
        if (!File.Exists(Veritabani) && File.Exists(eski)) Kopyala(eski, Veritabani);
        if (!File.Exists(Veritabani)) return;

        var yedekler = Directory.CreateDirectory(Path.Combine(Yol, "Yedek"));
        var bugunku = Path.Combine(yedekler.FullName, $"stokpusula_{DateTime.Today:yyyy-MM-dd}.db");
        if (!File.Exists(bugunku)) Kopyala(Veritabani, bugunku);
        foreach (var f in yedekler.GetFiles("stokpusula_*.db").OrderByDescending(f => f.Name).Skip(YedekSayisi)) f.Delete();
    }

    // Dosya kopyası yerine SQLite'ın kendi yedeği: henüz ana dosyaya yazılmamış kayıtlar da gelir.
    private static void Kopyala(string kaynak, string hedef)
    {
        var gecici = hedef + ".gecici";
        File.Delete(gecici);
        using (var k = new SqliteConnection($"Data Source={kaynak};Pooling=False"))
        using (var h = new SqliteConnection($"Data Source={gecici};Pooling=False")) { k.Open(); h.Open(); k.BackupDatabase(h); }
        File.Move(gecici, hedef);
    }
}
