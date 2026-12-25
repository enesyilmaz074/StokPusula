namespace StokPusula.Cekirdek;

/// <param name="BirimKar">Bir adet satılınca kazanılan tutar.</param>
/// <param name="KalanStok">Yeni mal geldiği gün elde kalması beklenen stok.</param>
/// <param name="TalepOrt">Mal geldikten sonra bir sonraki siparişe kadar beklenen talep.</param>
public record ButceKalemi(string Kod, int OnerilenAdet, int KoliAdedi, int MinSiparis, decimal Maliyet,
                          double BirimKar, double KalanStok, double TalepOrt, double TalepSapma)
{
    /// <summary>q adet alınırsa kaybedilmesi önlenen kârın beklenen değeri (gazeteci çocuk modeli).</summary>
    public double Deger(int q) => q <= 0 ? 0 : BirimKar * (BeklenenAsim(KalanStok) - BeklenenAsim(KalanStok + q));

    // E[max(0, Talep - x)], talep normal dağılır
    private double BeklenenAsim(double x)
    {
        if (TalepSapma <= 0) return Math.Max(0, TalepOrt - x);
        var z = (x - TalepOrt) / TalepSapma;
        return TalepSapma * Math.Exp(-z * z / 2) / Math.Sqrt(2 * Math.PI) + (TalepOrt - x) * (1 - NormalKumulatif(z));
    }

    // Abramowitz-Stegun 7.1.26, hata < 1,5e-7
    private static double NormalKumulatif(double z)
    {
        var x = Math.Abs(z) / Math.Sqrt(2);
        var t = 1 / (1 + .3275911 * x);
        var erf = 1 - ((((1.061405429 * t - 1.453152027) * t + 1.421413741) * t - .284496736) * t + .254829592) * t * Math.Exp(-x * x);
        return z >= 0 ? (1 + erf) / 2 : (1 - erf) / 2;
    }
}

public record ButcePlani(Dictionary<string, int> Adetler, decimal Tutar, double KorunanKar, double TamKar);

/// <summary>
/// Çoktan seçmeli sırt çantası problemi: her ürün için bir miktar (0, 1 koli, 2 koli, ...) seçilir,
/// toplam tutar bütçeyi aşmadan önlenen kâr kaybı en büyük yapılır. Dinamik programlama ile çözülür.
/// </summary>
public static class ButcePlanlayici
{
    private const int EnFazlaSecenek = 30;

    public static ButcePlani Planla(IReadOnlyList<ButceKalemi> kalemler, decimal butce)
    {
        var uygun = kalemler.Where(k => k.OnerilenAdet > 0 && k.Maliyet > 0 && k.BirimKar > 0).ToList();
        var tam = uygun.Sum(k => k.Deger(k.OnerilenAdet));
        var secim = uygun.ToDictionary(k => k.Kod, _ => 0);
        if (butce <= 0 || uygun.Count == 0) return new(secim, 0, 0, tam);
        if (uygun.Sum(k => k.OnerilenAdet * k.Maliyet) <= butce)
            return new(uygun.ToDictionary(k => k.Kod, k => k.OnerilenAdet), uygun.Sum(k => k.OnerilenAdet * k.Maliyet), tam, tam);

        var dp = DinamikCoz(uygun, butce);
        var ac = uygun.ToDictionary(k => k.Kod, _ => 0);
        Doldur(uygun, dp, butce);
        Doldur(uygun, ac, butce);          // yalnızca sezgisel çözüm
        var en = Deger(uygun, dp) >= Deger(uygun, ac) ? dp : ac;
        return new(en, Tutar(uygun, en), Deger(uygun, en), tam);
    }

    private static decimal Tutar(List<ButceKalemi> u, Dictionary<string, int> s) => u.Sum(k => s[k.Kod] * k.Maliyet);
    private static double Deger(List<ButceKalemi> u, Dictionary<string, int> s) => u.Sum(k => k.Deger(s[k.Kod]));
    private static int EnAz(ButceKalemi k) => StokHesaplayici.SiparisYuvarla(1, k.KoliAdedi, k.MinSiparis);

    private static Dictionary<string, int> DinamikCoz(List<ButceKalemi> u, decimal butce)
    {
        // 20.000 ₺'ye kadar 1 ₺ hassasiyet, üstünde bütçenin 10.000'de biri
        var izgara = butce <= 20_000 ? (int)Math.Ceiling(butce) : 10_000;
        var adim = butce / izgara;
        var en = new double[izgara + 1];
        var iz = new int[u.Count][];
        for (var i = 0; i < u.Count; i++)
        {
            var k = u[i];
            int koli = Math.Max(1, k.KoliAdedi), bas = EnAz(k);
            var artis = Math.Max(1, (int)Math.Ceiling(((k.OnerilenAdet - bas) / koli + 1) / (double)EnFazlaSecenek)) * koli;
            var secenekler = new List<(int Adet, int Agirlik, double Deger)>();
            for (var q = bas; q <= k.OnerilenAdet; q += artis)
            {
                // Tutar yukarı yuvarlanır, plan bütçeyi hiçbir zaman aşmaz.
                var agirlik = Math.Ceiling(q * k.Maliyet / adim);
                if (agirlik > izgara) break;
                secenekler.Add((q, (int)agirlik, k.Deger(q)));
            }
            var yeni = (double[])en.Clone();
            iz[i] = new int[izgara + 1];
            foreach (var (adet, agirlik, deger) in secenekler)
                for (var b = agirlik; b <= izgara; b++)
                    if (en[b - agirlik] + deger > yeni[b] + 1e-12) { yeni[b] = en[b - agirlik] + deger; iz[i][b] = adet; }
            en = yeni;
        }
        var secim = new Dictionary<string, int>();
        var kalan = izgara;
        for (var i = u.Count - 1; i >= 0; i--)
        {
            var adet = iz[i][kalan];
            secim[u[i].Kod] = adet;
            if (adet > 0) kalan -= (int)Math.Ceiling(adet * u[i].Maliyet / adim);
        }
        return secim;
    }

    /// <summary>Yuvarlamadan artan parayı, lira başına en çok kâr koruyan kolilere harcar.</summary>
    private static void Doldur(List<ButceKalemi> u, Dictionary<string, int> secim, decimal butce)
    {
        var kalan = butce - Tutar(u, secim);
        while (true)
        {
            ButceKalemi? en = null; var enOran = 1e-9; var enArtis = 0;
            foreach (var k in u)
            {
                var artis = secim[k.Kod] == 0 ? EnAz(k) : Math.Max(1, k.KoliAdedi);
                if (secim[k.Kod] + artis > k.OnerilenAdet || artis * k.Maliyet > kalan) continue;
                var oran = (k.Deger(secim[k.Kod] + artis) - k.Deger(secim[k.Kod])) / (double)(artis * k.Maliyet);
                if (oran > enOran) (en, enOran, enArtis) = (k, oran, artis);
            }
            if (en is null) return;
            secim[en.Kod] += enArtis;
            kalan -= enArtis * en.Maliyet;
        }
    }
}
