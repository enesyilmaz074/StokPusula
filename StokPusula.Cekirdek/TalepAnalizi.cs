namespace StokPusula.Cekirdek;

public enum Trend { Belirsiz, Yavasliyor, Dengeli, Hizlaniyor }

public static class TalepAnalizi
{
    /// <summary>Bu kadar gün satılmayan ürün ölü stoktur.</summary>
    public const int OluGun = 90;
    /// <summary>Elde bundan uzun süre yetecek mal varsa fazlası "fazla stok" sayılır (6 ay).</summary>
    public const int FazlaGun = 180;

    /// <summary>Önümüzdeki 6 ayın beklenen satışının üzerinde kalan adet.</summary>
    public static int FazlaAdet(int stok, TalepTahmini tahmin, DateOnly bugun)
        => tahmin.AylikOrtalama > 0 ? Math.Max(0, stok - (int)Math.Ceiling(Math.Round(tahmin.Talep(bugun, FazlaGun), 4))) : 0;

    /// <summary>
    /// Son 30 günün satış hızını ondan önceki en çok 180 günün hızıyla kıyaslar. %25 ve üstü fark trend sayılır.
    /// Önceki dönem 90 günden kısaysa ya da satış çok azsa (tesadüf payı yüksek) Belirsiz döner.
    /// </summary>
    public static Trend TrendBul(int son30Adet, int oncekiAdet, int oncekiGun)
    {
        if (oncekiGun < 90) return Trend.Belirsiz;
        var beklenen = oncekiAdet / (double)oncekiGun * 30;
        if (Math.Max(beklenen, son30Adet) < 10) return Trend.Belirsiz;
        if (beklenen == 0) return Trend.Hizlaniyor;
        var oran = Math.Round(son30Adet / beklenen, 4);
        return oran >= 1.25 ? Trend.Hizlaniyor : oran <= 0.75 ? Trend.Yavasliyor : Trend.Dengeli;
    }
}
