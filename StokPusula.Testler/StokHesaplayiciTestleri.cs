using StokPusula.Cekirdek;

namespace StokPusula.Testler;

public class StokHesaplayiciTestleri
{
    private static UrunVerisi U(string kod, decimal ciro, int[] ay, int stok = 0, int gun = 14) => new(kod, kod, ciro, ay, gun, stok);
    private static int[] Sabit(int n) => Enumerable.Repeat(n, 12).ToArray();

    [Fact]
    public void Abc_sinirlari_kumulatif_ciroya_gore_belirlenir()
    {
        var s = StokHesaplayici.Hesapla([U("a", 80, Sabit(1)), U("b", 15, Sabit(1)), U("c", 5, Sabit(1))]);
        Assert.Equal("ABC", string.Concat(s.Select(x => x.Abc)));
    }

    [Fact]
    public void Cironun_cogunu_getiren_tek_urun_A_sinifidir()
        => Assert.Equal('A', StokHesaplayici.Hesapla([U("a", 85, Sabit(1)), U("b", 15, Sabit(1))])[0].Abc);

    [Fact]
    public void Sabit_talep_X_sinifidir_ve_emniyet_stogu_istemez()
    {
        var s = StokHesaplayici.Hesapla([U("a", 100, Sabit(50))]).Single();
        Assert.Equal('X', s.Xyz);
        Assert.Equal(0, s.EmniyetStogu);
    }

    [Fact]
    public void Tek_ayda_patlayan_talep_Z_sinifidir()
        => Assert.Equal('Z', StokHesaplayici.Hesapla([U("a", 100, [0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 120])]).Single().Xyz);

    [Theory]
    [InlineData(25, 0)]   // sipariş noktasının üstünde
    [InlineData(24, 50)]  // tam noktada: 30 günlük talep (49,3 → 50)
    [InlineData(20, 54)]  // 4 eksik + 50
    public void Siparis_yalnizca_stok_noktaya_inince_onerilir(int stok, int beklenen)
    {
        var s = StokHesaplayici.Hesapla([U("a", 100, Sabit(50), stok)]).Single();
        Assert.Equal(24, s.SiparisNoktasi);
        Assert.Equal(beklenen, s.OnerilenSiparis);
    }

    [Fact]
    public void Satisi_olmayan_urun_hesaba_girmez()
        => Assert.Empty(StokHesaplayici.Hesapla([U("a", 0, Sabit(0))]));

    [Fact]
    public void Uc_aydan_az_veri_reddedilir()
        => Assert.Throws<ArgumentException>(() => StokHesaplayici.Hesapla([U("a", 1, [1, 2])]));
}
