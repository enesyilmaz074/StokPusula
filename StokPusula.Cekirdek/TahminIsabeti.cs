namespace StokPusula.Cekirdek;

public record UrunGecmisi(string Kod, string Ad, IReadOnlyList<int> Aylar, MevsimAyari Mevsim);
public record AyIsabeti(DateOnly Ay, double Tahmin, int Gercek, double MutlakHata);
public record UrunIsabeti(string Kod, string Ad, double Tahmin, int Gercek, double MutlakHata);
public record IsabetSonucu(List<AyIsabeti> Aylar, List<UrunIsabeti> Urunler, double Sapma, double BasitSapma, double Yon);

/// <summary>
/// Geriye dönük sınama: geçmiş her ay için YALNIZCA o aydan önceki veriyle tahmin yapılır, gerçekle kıyaslanır.
/// Sapma = toplam mutlak hata / toplam gerçek satış (WAPE).
/// </summary>
public static class TahminIsabeti
{
    public const int EnFazlaAy = 6, EnAzGecmis = 3;

    /// <param name="sonrakiAy">Geçmişin bittiği aydan sonraki ay.</param>
    public static IsabetSonucu? Olc(IReadOnlyList<UrunGecmisi> urunler, DateOnly sonrakiAy)
    {
        var n = urunler.Count == 0 ? 0 : urunler.Max(u => u.Aylar.Count);
        if (n <= EnAzGecmis) return null;
        var satirlar = (from u in urunler
                        from t in Enumerable.Range(Math.Max(EnAzGecmis, n - EnFazlaAy), n - Math.Max(EnAzGecmis, n - EnFazlaAy))
                        let once = u.Aylar.Take(t).ToArray()
                        where once.Any(a => a > 0)
                        let ay = sonrakiAy.AddMonths(t - n)
                        let tahmin = new TalepTahmini(once, ay, u.Mevsim).AyTalebi(ay.Month)
                        select (u, ay, tahmin, gercek: u.Aylar[t], basit: (double)once[^1])).ToList();
        double toplam = satirlar.Sum(s => s.gercek);
        if (toplam == 0) return null;
        return new(
            satirlar.GroupBy(s => s.ay).OrderBy(g => g.Key)
                .Select(g => new AyIsabeti(g.Key, g.Sum(s => s.tahmin), g.Sum(s => s.gercek), g.Sum(s => Math.Abs(s.tahmin - s.gercek)))).ToList(),
            satirlar.GroupBy(s => s.u).Select(g => new UrunIsabeti(g.Key.Kod, g.Key.Ad, g.Sum(s => s.tahmin), g.Sum(s => s.gercek),
                g.Sum(s => Math.Abs(s.tahmin - s.gercek)))).OrderByDescending(x => x.MutlakHata).ToList(),
            satirlar.Sum(s => Math.Abs(s.tahmin - s.gercek)) / toplam,
            satirlar.Sum(s => Math.Abs(s.basit - s.gercek)) / toplam,
            satirlar.Sum(s => s.tahmin - s.gercek) / toplam);
    }
}
