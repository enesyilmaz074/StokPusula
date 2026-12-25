namespace StokPusula.Cekirdek;

public record ZamOnerisi(int Adet, decimal Tutar, decimal NetKazanc, int KacGunluk);

/// <summary>
/// Zam gelmeden fazladan ne kadar mal almak kârlı?
/// t gün sonra satılacak bir adedi bugün almak zam kadar kazandırır, ama parayı t gün bağlar.
/// Kazanç = maliyet × zam − maliyet × yıllık para maliyeti × t / 365. Kazancın sıfırlandığı güne kadar alınır.
/// </summary>
public static class ZamHesabi
{
    public static int BasaBasGun(double zam, double yillikMaliyet)
        => yillikMaliyet <= 0 ? int.MaxValue : (int)Math.Min(int.MaxValue, Math.Floor(Math.Round(365 * zam / yillikMaliyet, 6)));

    public static ZamOnerisi Hesapla(TalepTahmini tahmin, DateOnly bugun, int pozisyon, decimal maliyet, double zam,
                                     double yillikMaliyet, int enFazlaGun, int koliAdedi, int minSiparis)
    {
        var bos = new ZamOnerisi(0, 0, 0, 0);
        var son = Math.Min(enFazlaGun, BasaBasGun(zam, yillikMaliyet));
        if (son <= 0 || zam <= 0 || maliyet <= 0) return bos;

        var koli = Math.Max(1, koliAdedi);
        var adet = (int)Math.Floor(Math.Round(tahmin.Talep(bugun, son) - pozisyon, 4)) / koli * koli;  // tam koliye aşağı
        if (adet <= 0 || adet < minSiparis) return bos;

        // Alınan her adedin satılacağı günü bulup kazancını topla
        double birikenTalep = 0, kazanc = 0;
        var sonGun = 0;
        for (var g = 1; g <= son; g++)
        {
            var once = Math.Clamp(birikenTalep - pozisyon, 0, adet);
            birikenTalep += tahmin.Talep(bugun.AddDays(g - 1), 1);
            var bugunku = Math.Clamp(birikenTalep - pozisyon, 0, adet) - once;
            if (bugunku <= 0) continue;
            kazanc += bugunku * (zam - yillikMaliyet * g / 365);
            sonGun = g;
        }
        return new(adet, adet * maliyet, (decimal)kazanc * maliyet, sonGun);
    }
}
