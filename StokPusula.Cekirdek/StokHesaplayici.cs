namespace StokPusula.Cekirdek;

/// <summary>Bir ürünün hesaba giren bilgileri. AylikSatis: eskiden yeniye, satışsız aylar 0.</summary>
public record UrunVerisi(string Kod, string Ad, decimal Ciro, IReadOnlyList<int> AylikSatis,
                         int TedarikGun, int MevcutStok, int KoliAdedi = 1, int MinSiparis = 0,
                         MevsimAyari Mevsim = MevsimAyari.SezonlukDegil, IReadOnlyList<int>? UzunGecmis = null);

/// <summary>Kullanıcının değiştirebileceği ayarlar.</summary>
public record HesapAyarlari
{
    public double ZDegeriA { get; init; } = 1.645;   // %95 hizmet düzeyi
    public double ZDegeriB { get; init; } = 1.282;   // %90
    public double ZDegeriC { get; init; } = 1.036;   // %85
    public int SiparisKapsamaGun { get; init; } = 30; // sipariş kaç günlük talebi karşılasın
}

public record UrunSonucu(string Kod, string Ad, char Abc, char Xyz, double AylikOrtalama, double Cv,
                         int EmniyetStogu, int SiparisNoktasi, int MevcutStok, int OnerilenSiparis,
                         TalepTahmini Tahmin)
{
    public string Sinif => $"{Abc}{Xyz}";
    public bool SiparisGerekli => OnerilenSiparis > 0;
}

public static class StokHesaplayici
{
    public const double AyGun = 365.0 / 12;

    public static List<UrunSonucu> Hesapla(IEnumerable<UrunVerisi> urunler, HesapAyarlari? ayar = null, DateOnly? bugun = null)
    {
        var gun = bugun ?? new DateOnly(2000, 1, 1);
        var buAy = new DateOnly(gun.Year, gun.Month, 1);
        ayar ??= new HesapAyarlari();
        foreach (var u in urunler = urunler.ToList())
            if (u.AylikSatis.Count < 3)
                throw new ArgumentException($"{u.Kod}: en az 3 aylık satış verisi gerekir.");

        // Hiç satışı olmayan ürünün talebi ölçülemez, hesaba girmez.
        var sirali = urunler.Where(u => u.AylikSatis.Any(a => a > 0))
                            .OrderByDescending(u => u.Ciro)
                            .ThenBy(u => u.Kod, StringComparer.Ordinal).ToList();
        var toplam = sirali.Sum(u => u.Ciro);
        decimal kumulatif = 0;
        var sonuc = new List<UrunSonucu>();

        foreach (var u in sirali)
        {
            // Sınırı aşan ürün üst sınıfta kalır. Böylece az ürünlü işletmede
            // cironun %85'ini tek başına getiren ürün yanlışlıkla B olmaz.
            var abc = kumulatif < 0.80m * toplam ? 'A' : kumulatif < 0.95m * toplam ? 'B' : 'C';
            kumulatif += u.Ciro;

            var ort = u.AylikSatis.Average();
            var sapma = Math.Sqrt(u.AylikSatis.Sum(a => (a - ort) * (a - ort)) / (u.AylikSatis.Count - 1));
            var cv = Math.Round(sapma / ort, 4);
            var xyz = cv <= 0.5 ? 'X' : cv <= 1.0 ? 'Y' : 'Z';

            var z = abc switch { 'A' => ayar.ZDegeriA, 'B' => ayar.ZDegeriB, _ => ayar.ZDegeriC };
            // Tedarik süresindeki talep ve belirsizlik. Sezonluk üründe ortalama yerine o günlerin beklentisi kullanılır.
            var tahmin = new TalepTahmini(u.UzunGecmis ?? u.AylikSatis, buAy, u.Mevsim);
            var emniyet = Yukari(z * tahmin.Sapma(gun, u.TedarikGun));
            var nokta = Yukari(tahmin.Talep(gun, u.TedarikGun)) + emniyet;

            // Stok sipariş noktasına indiyse: noktaya tamamla + mal geldikten sonraki kapsama süresinin talebi
            var siparis = u.MevcutStok <= nokta && nokta > 0
                ? SiparisYuvarla(nokta - u.MevcutStok + Yukari(tahmin.Talep(gun.AddDays(u.TedarikGun), ayar.SiparisKapsamaGun)), u.KoliAdedi, u.MinSiparis)
                : 0;

            sonuc.Add(new(u.Kod, u.Ad, abc, xyz, ort, cv, emniyet, nokta, u.MevcutStok, siparis, tahmin));
        }
        return sonuc;
    }

    /// <summary>Önce minimum siparişe tamamlar, sonra tam koliye yuvarlar: 137 adet, 100'lük koli → 200.</summary>
    public static int SiparisYuvarla(int ihtiyac, int koliAdedi, int minSiparis)
    {
        if (ihtiyac <= 0) return 0;
        var koli = Math.Max(1, koliAdedi);
        return (Math.Max(ihtiyac, minSiparis) + koli - 1) / koli * koli;
    }

    private static int Yukari(double x) => (int)Math.Ceiling(Math.Round(x, 4));
}
