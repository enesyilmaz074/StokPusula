using StokPusula.Cekirdek;

namespace StokPusula.Testler;

public class MevsimTestleri
{
    // Aralık → Kasım, okul çantası
    private static readonly int[] Canta = [4, 3, 8, 3, 2, 2, 3, 12, 46, 58, 14, 5];
    private static readonly DateOnly Aralik = new(2026, 12, 1);

    [Fact]
    public void Okul_cantasi_sezonluk_bulunur_ve_kisin_az_eylulde_cok_beklenir()
    {
        var t = new TalepTahmini(Canta, Aralik);
        Assert.True(t.Sezonluk);
        Assert.True(t.AyTalebi(1) < 6);
        Assert.True(t.AyTalebi(9) > 40);
        Assert.Equal(Canta.Average(), Enumerable.Range(1, 12).Average(t.AyTalebi), 6);   // yıl toplamı korunur
    }

    [Fact]
    public void Duzgun_satan_ve_tek_seferlik_patlayan_urun_sezonluk_sayilmaz()
    {
        Assert.False(new TalepTahmini([100, 95, 110, 105, 98, 102, 97, 108, 120, 115, 100, 99], Aralik).Sezonluk);
        Assert.False(new TalepTahmini([5, 5, 5, 5, 200, 5, 5, 5, 5, 5, 5, 5], Aralik).Sezonluk);
    }

    [Fact]
    public void Iki_yil_benzemiyorsa_sezonluk_sayilmaz()
    {
        Assert.True(new TalepTahmini([.. Canta, .. Canta], Aralik).Sezonluk);
        Assert.False(new TalepTahmini([.. Canta.Reverse(), .. Canta], Aralik).Sezonluk);
    }

    [Fact]
    public void Bir_yildan_kisa_veride_mevsim_aranmaz()
        => Assert.False(new TalepTahmini(Canta[1..], Aralik).Sezonluk);

    [Fact]
    public void Canta_aralikta_onerilmez_agustosta_onerilir()
    {
        int Oneri(DateOnly gun, int[] gecmis) => StokHesaplayici.Hesapla(
            [new("a", "a", 100, gecmis, 21, 15, Mevsim: MevsimAyari.Otomatik)], null, gun).Single().OnerilenSiparis;
        Assert.Equal(0, Oneri(new(2026, 12, 26), Canta));
        int[] agustos = [.. Canta[8..], .. Canta[..8]];   // Ağustos → Temmuz
        Assert.True(Oneri(new(2027, 8, 1), agustos) > 60);
    }
}

public class ButceTestleri
{
    private static ButceKalemi K(string kod, int oneri, decimal maliyet, double kar, double kalan = 0, int koli = 1, int min = 0, double sapma = 3)
        => new(kod, oneri, koli, min, maliyet, kar, kalan, oneri, sapma);

    [Fact]
    public void Butce_yeterse_hepsi_alinir()
    {
        var p = ButcePlanlayici.Planla([K("a", 10, 5, 2), K("b", 4, 10, 3)], 90);
        Assert.Equal(90, p.Tutar);
        Assert.Equal(p.TamKar, p.KorunanKar, 9);
    }

    [Fact]
    public void Ayni_urunde_once_stogu_biten_secilir()
    {
        var p = ButcePlanlayici.Planla([K("dolu", 10, 10, 4, kalan: 8), K("bos", 10, 10, 4)], 50);
        Assert.Equal(5, p.Adetler["bos"]);
        Assert.Equal(0, p.Adetler["dolu"]);
    }

    [Fact]
    public void Rastgele_problemlerde_kaba_kuvvet_cozumune_esit_ve_butce_asilmaz()
    {
        var r = new Random(7);
        for (var deneme = 0; deneme < 300; deneme++)
        {
            var u = Enumerable.Range(0, 4).Select(i =>
            {
                var koli = r.Next(1, 4); var min = r.Next(0, 5);
                return K($"u{i}", StokHesaplayici.SiparisYuvarla(r.Next(3, 13), koli, min), r.Next(5, 60), r.Next(1, 30), r.Next(0, 6), koli, min, r.Next(0, 5));
            }).ToList();
            var butce = Math.Round(u.Sum(k => k.OnerilenAdet * k.Maliyet) * (decimal)(.2 + .6 * r.NextDouble()));
            var p = ButcePlanlayici.Planla(u, butce);
            Assert.True(p.Tutar <= butce);
            foreach (var k in u) { var q = p.Adetler[k.Kod]; Assert.True(q == 0 || (q % k.KoliAdedi == 0 && q >= k.MinSiparis && q <= k.OnerilenAdet)); }
            Assert.True(p.KorunanKar >= Kaba(u, 0, butce) * .999, $"deneme {deneme}: {p.KorunanKar} < {Kaba(u, 0, butce)}");
        }
    }

    private static double Kaba(List<ButceKalemi> u, int i, decimal kalan)
    {
        if (i == u.Count) return 0;
        var k = u[i]; var en = Kaba(u, i + 1, kalan);
        for (var q = StokHesaplayici.SiparisYuvarla(1, k.KoliAdedi, k.MinSiparis); q <= k.OnerilenAdet && q * k.Maliyet <= kalan; q += k.KoliAdedi)
            en = Math.Max(en, k.Deger(q) + Kaba(u, i + 1, kalan - q * k.Maliyet));
        return en;
    }
}

public class ZamVeIsabetTestleri
{
    private static readonly DateOnly Gun = new(2026, 6, 1);
    private static readonly TalepTahmini Gunde12 = new(Enumerable.Repeat(365, 12).ToArray(), Gun);

    [Fact]
    public void Basa_bas_gunu() => Assert.Equal(73, ZamHesabi.BasaBasGun(.10, .50));

    [Fact]
    public void Eldeki_stok_dusulur_ve_kazanc_elle_hesapla_tutar()
    {
        var z = ZamHesabi.Hesapla(Gunde12, Gun, 120, 100, .10, .50, 180, 1, 0);
        Assert.Equal(73 * 12 - 120, z.Adet);
        Assert.Equal(73, z.KacGunluk);
        // 11..73. günler: 12 adet × 100 ₺ × (0,10 − 0,50 × g / 365)
        var elle = Enumerable.Range(11, 63).Sum(g => 1200 * (.10 - .50 * g / 365));
        Assert.Equal(elle, (double)z.NetKazanc, 2);
    }

    [Fact]
    public void Stok_yeterliyse_ya_da_en_fazla_gun_kisaysa_alinmaz()
    {
        Assert.Equal(0, ZamHesabi.Hesapla(Gunde12, Gun, 2000, 100, .10, .50, 180, 1, 0).Adet);
        Assert.Equal(12 * 30, ZamHesabi.Hesapla(Gunde12, Gun, 0, 100, .10, .50, 30, 1, 0).Adet);
    }

    [Fact]
    public void Isabet_yalnizca_gecmis_veriyi_kullanir()
    {
        var s = TahminIsabeti.Olc([new("a", "a", [10, 10, 10, 20], MevsimAyari.Otomatik)], Gun)!;
        Assert.Equal(10, s.Aylar.Single().Tahmin, 9);
        Assert.Equal(.5, s.Sapma, 9);
        Assert.Equal(-.5, s.Yon, 9);
        Assert.Null(TahminIsabeti.Olc([new("a", "a", [1, 2, 3], MevsimAyari.Otomatik)], Gun));
    }
}
