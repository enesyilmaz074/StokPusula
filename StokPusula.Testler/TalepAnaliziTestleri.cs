using StokPusula.Cekirdek;

namespace StokPusula.Testler;

public class TalepAnaliziTestleri
{
    [Theory]
    [InlineData(137, 100, 0, 200)]
    [InlineData(200, 100, 0, 200)]
    [InlineData(5, 1, 20, 20)]     // minimum sipariş
    [InlineData(5, 12, 20, 24)]    // minimum + koli
    [InlineData(7, 0, 0, 7)]       // koli bilgisi yok
    [InlineData(0, 12, 20, 0)]     // ihtiyaç yoksa minimum da uygulanmaz
    public void Siparis_koliye_ve_minimuma_yuvarlanir(int ihtiyac, int koli, int min, int beklenen)
        => Assert.Equal(beklenen, StokHesaplayici.SiparisYuvarla(ihtiyac, koli, min));

    [Theory]
    [InlineData(50, 180, 180, Trend.Hizlaniyor)]
    [InlineData(38, 180, 180, Trend.Hizlaniyor)]
    [InlineData(37, 180, 180, Trend.Dengeli)]
    [InlineData(30, 180, 180, Trend.Dengeli)]
    [InlineData(22, 180, 180, Trend.Yavasliyor)]
    [InlineData(3, 12, 180, Trend.Belirsiz)]    // çok az satış
    [InlineData(50, 60, 60, Trend.Belirsiz)]    // geçmiş kısa
    [InlineData(40, 0, 180, Trend.Hizlaniyor)]
    public void Trend_son_30_gunu_onceki_donemle_kiyaslar(int son, int onceki, int gun, Trend beklenen)
        => Assert.Equal(beklenen, TalepAnalizi.TrendBul(son, onceki, gun));

    [Fact]
    public void Yetme_suresi_ve_fazla_adet()
    {
        var bugun = new DateOnly(2026, 6, 1);
        var t = new TalepTahmini(Enumerable.Repeat(365, 12).ToArray(), bugun);   // günde 12 adet
        Assert.Equal(8, t.YetmeGunu(96, bugun)!.Value, 6);
        Assert.Equal(100, TalepAnalizi.FazlaAdet(180 * 12 + 100, t, bugun));
        Assert.Equal(0, TalepAnalizi.FazlaAdet(180 * 12, t, bugun));
        Assert.Null(new TalepTahmini(new int[12], bugun).YetmeGunu(5, bugun));
    }
}
