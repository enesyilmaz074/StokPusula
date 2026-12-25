using Microsoft.EntityFrameworkCore;
using StokPusula.Cekirdek;
using StokPusula.Data;

namespace StokPusula.Servisler;

/// <summary>Bir ürünün bugünkü durumu. Sonuc null ise dönemde satışı yoktur.</summary>
public record UrunDurumu(Urun Urun, UrunSonucu? Sonuc, IReadOnlyList<int> AylikSatis, DateOnly? SonSatis,
                         Trend Trend, bool SatisDurmus, DateOnly Bugun)
{
    public decimal Maliyet => Urun.AlisFiyati ?? Urun.SatisFiyati;
    public decimal StokDegeri => Urun.MevcutStok * Maliyet;
    public double GunlukSatis => (Sonuc?.AylikOrtalama ?? 0) / StokHesaplayici.AyGun;
    public double? YetmeGunu => Sonuc?.Tahmin.YetmeGunu(Urun.MevcutStok, Bugun);
    public bool Sezonluk => Sonuc?.Tahmin.Sezonluk == true;
    /// <summary>Bugün sipariş verilse mal geldiği günkü talebin yıl ortalamasına oranı.</summary>
    public double SezonOrani => Sonuc?.Tahmin.SezonOrani(Bugun.AddDays(Urun.TedarikGun)) ?? 1;
    /// <summary>Eldeki mal, yeni sipariş gelene kadar yetmiyor ve yolda mal yok.</summary>
    public bool Acil => YetmeGunu < Urun.TedarikGun && Urun.YoldakiStok == 0 && !SatisDurmus;
    public bool OluStok => SatisDurmus && Urun.MevcutStok > 0;
    public int FazlaAdet => OluStok || Sonuc is null ? 0 : TalepAnalizi.FazlaAdet(Urun.MevcutStok, Sonuc.Tahmin, Bugun);
    public decimal FazlaDeger => FazlaAdet * Maliyet;
    /// <summary>90 gündür satmayan ürüne sipariş önerilmez, yoksa ölü stok büyür.</summary>
    public int Siparis => SatisDurmus ? 0 : Sonuc?.OnerilenSiparis ?? 0;
    public decimal SiparisTutari => Siparis * Maliyet;
}

public record AnalizSonucu(List<UrunDurumu> Urunler, DateOnly? Baslangic, DateOnly? Bitis, int AySayisi,
                           DateOnly? SonSatis, double KapsamaGun)
{
    public bool Yeterli => AySayisi >= StokServisi.EnAzAy;
    public IEnumerable<UrunDurumu> Hesaplanan => Urunler.Where(u => u.Sonuc is not null);
    public IEnumerable<UrunDurumu> Siparisler => Urunler.Where(u => u.Siparis > 0);
    public decimal EnvanterDegeri => Urunler.Sum(u => u.StokDegeri);
    public decimal SiparisTutari => Siparisler.Sum(u => u.SiparisTutari);
    public int StokuBiten => Urunler.Count(u => u.Urun.MevcutStok == 0);
    public decimal OluStokTutari => Urunler.Where(u => u.OluStok).Sum(u => u.StokDegeri);
    public decimal FazlaStokTutari => Urunler.Sum(u => u.FazlaDeger);
    public int AlisFiyatiEksik => Urunler.Count(u => u.Urun.AlisFiyati is null);
    /// <summary>Emniyet stoğunun parasal karşılığı.</summary>
    public decimal EmniyetDegeri => Hesaplanan.Sum(u => u.Sonuc!.EmniyetStogu * u.Maliyet);
    /// <summary>Her siparişte gelen malın ortalama olarak rafta duran yarısı.</summary>
    public decimal DonguDegeri => Hesaplanan.Sum(u => (decimal)(u.GunlukSatis * KapsamaGun / 2) * u.Maliyet);
}

/// <summary>Veritabanından bir kez okunan, farklı ayarlarla tekrar tekrar hesaplanabilen veri.</summary>
public record AnalizGirdisi(List<Urun> Urunler, List<UrunVerisi> Veriler, Dictionary<int, DateOnly> SonSatislar,
                            Dictionary<int, Trend> Trendler, DateOnly? Baslangic, DateOnly? Bitis, int AySayisi,
                            DateOnly? IlkSatis, DateOnly? SonSatis, DateOnly Bugun);

public record SayimSatiri(Urun Urun, char Sinif, DateOnly? Tarih);

/// <summary>
/// Tüm veri işlemleri buradan geçer. Her sorgu kullaniciId ile süzülür:
/// bir işletme başka bir işletmenin verisini göremez ve değiştiremez.
/// </summary>
public class StokServisi(IDbContextFactory<ApplicationDbContext> fabrika)
{
    /// <summary>Kayıtlara yazılacak kişi adı. Sayfa açılırken oturumdan doldurulur.</summary>
    public string Yapan { get; set; } = "";

    public const int EnAzAy = 3;
    public const int EnFazlaAy = 12;
    private const int UzunAy = 36;

    /// <summary>Hizmet düzeyi (%) → standart normal dağılımın Z değeri.</summary>
    public static readonly SortedDictionary<double, double> ZTablosu = new()
    {
        [80] = 0.842, [85] = 1.036, [90] = 1.282, [95] = 1.645, [97.5] = 1.960, [98] = 2.054, [99] = 2.326
    };

    public static string KodDuzelt(string kod) => kod.Trim().ToUpperInvariant();

    // ---------- Ürünler ----------
    public async Task<List<Urun>> UrunleriGetir(string kullaniciId)
    {
        await using var db = await fabrika.CreateDbContextAsync();
        return await db.Urunler.AsNoTracking().Where(u => u.KullaniciId == kullaniciId)
            .OrderBy(u => u.Ad).ToListAsync();
    }

    /// <summary>Hata varsa açıklamasını, yoksa null döndürür.</summary>
    public async Task<string?> UrunKaydet(string kullaniciId, Urun form)
    {
        await using var db = await fabrika.CreateDbContextAsync();
        var kod = KodDuzelt(form.Kod);
        if (await db.Urunler.AnyAsync(u => u.KullaniciId == kullaniciId && u.Kod == kod && u.Id != form.Id))
            return $"\"{kod}\" kodlu bir ürününüz zaten var.";

        var urun = form.Id == 0
            ? db.Urunler.Add(new Urun { KullaniciId = kullaniciId }).Entity
            : await db.Urunler.SingleOrDefaultAsync(u => u.Id == form.Id && u.KullaniciId == kullaniciId);
        if (urun is null) return "Ürün bulunamadı.";

        urun.Kod = kod;
        urun.Ad = form.Ad.Trim();
        StokDegistir(urun, form.MevcutStok, form.Id == 0 ? HareketTuru.Acilis : HareketTuru.ManuelDuzeltme, Yapan);
        urun.YoldakiStok = form.YoldakiStok;
        urun.TedarikGun = form.TedarikGun;
        urun.SatisFiyati = form.SatisFiyati;
        urun.AlisFiyati = form.AlisFiyati;
        urun.Tedarikci = (form.Tedarikci ?? "").Trim();
        urun.KoliAdedi = form.KoliAdedi;
        urun.MinSiparis = form.MinSiparis;
        urun.Mevsim = form.Mevsim;
        await db.SaveChangesAsync();
        return null;
    }

    public async Task UrunSil(string kullaniciId, int id)
    {
        await using var db = await fabrika.CreateDbContextAsync();
        await db.Urunler.Where(u => u.Id == id && u.KullaniciId == kullaniciId).ExecuteDeleteAsync();
    }

    public async Task SiparisVerildi(string kullaniciId, string kod, int adet)
    {
        if (adet <= 0) return;
        await using var db = await fabrika.CreateDbContextAsync();
        await db.Urunler.Where(u => u.KullaniciId == kullaniciId && u.Kod == kod)
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.YoldakiStok, u => u.YoldakiStok + adet));
    }

    /// <summary>Yoldaki siparişin tamamı depoya girer, tutarı tedarikçi borcuna yazılır. Kullanıcıya gösterilecek metni döndürür.</summary>
    public async Task<string?> SiparisGeldi(string kullaniciId, int id)
    {
        await using var db = await fabrika.CreateDbContextAsync();
        var urun = await db.Urunler.SingleOrDefaultAsync(u => u.KullaniciId == kullaniciId && u.Id == id);
        if (urun is null || urun.YoldakiStok == 0) return null;
        var adet = urun.YoldakiStok;
        StokDegistir(urun, urun.MevcutStok + adet, HareketTuru.MalKabul, Yapan);
        urun.YoldakiStok = 0;
        var metin = $"{urun.Ad}: {adet:N0} adet stoğa eklendi.";
        if (urun.AlisFiyati is { } alis)
        {
            db.Kasa.Add(new KasaHareketi
            {
                KullaniciId = kullaniciId, Zaman = DateTime.Now, Tur = KasaTuru.MalKabul, BorcTutar = adet * alis,
                Tedarikci = urun.Tedarikci, Kim = Yapan, Aciklama = Kisalt($"{urun.Ad}, {adet:N0} adet")
            });
            metin += $" ₺{adet * alis:N0} {(urun.Tedarikci == "" ? "tedarikçi" : urun.Tedarikci)} borcuna yazıldı.";
        }
        else metin += " Alış fiyatı olmadığı için borç yazılmadı.";
        await db.SaveChangesAsync();
        return metin;
    }

    private static string Kisalt(string x) => x.Length <= 200 ? x : x[..200];

    /// <summary>Eldeki stok yalnızca buradan değişir, böylece her değişiklik geçmişe yazılır.</summary>
    internal static void StokDegistir(Urun urun, int yeni, HareketTuru tur, string kim)
    {
        if (urun.MevcutStok == yeni && tur != HareketTuru.Sayim) return;
        urun.Hareketler.Add(new StokHareketi { Zaman = DateTime.Now, Tur = tur, Onceki = urun.MevcutStok, Yeni = yeni, Kim = kim });
        urun.MevcutStok = yeni;
    }

    public async Task<List<StokHareketi>> HareketleriGetir(string kullaniciId, int? urunId, int adet)
    {
        await using var db = await fabrika.CreateDbContextAsync();
        return await db.Hareketler.AsNoTracking().Include(h => h.Urun)
            .Where(h => h.Urun!.KullaniciId == kullaniciId && (urunId == null || h.UrunId == urunId))
            .OrderByDescending(h => h.Zaman).ThenByDescending(h => h.Id).Take(adet).ToListAsync();
    }

    // ---------- Döngüsel sayım ----------
    /// <summary>A ürünü ayda bir, B 3 ayda bir, C yılda bir sayılır.</summary>
    public static int SayimAraligi(char sinif) => sinif switch { 'A' => 1, 'B' => 3, _ => 12 };

    /// <summary>Tarih null ise hiç sayılmamıştır. Sınıfı hesaplanamayan ürün C kabul edilir.</summary>
    public async Task<List<SayimSatiri>> SayimListesi(string kullaniciId)
        => (await AnalizEt(kullaniciId)).Urunler
            .Select(u => { var sinif = u.Sonuc?.Abc ?? 'C'; return new SayimSatiri(u.Urun, sinif, u.Urun.SonSayim?.AddMonths(SayimAraligi(sinif))); })
            .OrderBy(x => x.Sinif).ThenBy(x => x.Tarih ?? DateOnly.MinValue).ThenBy(x => x.Urun.Ad).ToList();

    public async Task<string?> SayimKaydet(string kullaniciId, int id, int fiili)
    {
        if (fiili is < 0 or > 10_000_000) return "Sayılan adet 0 veya daha büyük olmalı.";
        await using var db = await fabrika.CreateDbContextAsync();
        var urun = await db.Urunler.SingleOrDefaultAsync(u => u.KullaniciId == kullaniciId && u.Id == id);
        if (urun is null) return "Ürün bulunamadı.";
        StokDegistir(urun, fiili, HareketTuru.Sayim, Yapan);
        urun.SonSayim = DateOnly.FromDateTime(DateTime.Today);
        await db.SaveChangesAsync();
        return null;
    }

    // ---------- Satışlar ----------
    public async Task<(List<Satis> Satirlar, int Toplam)> SatislariGetir(string kullaniciId, int adet)
    {
        await using var db = await fabrika.CreateDbContextAsync();
        var sorgu = db.Satislar.AsNoTracking().Where(s => s.Urun!.KullaniciId == kullaniciId);
        return (await sorgu.Include(s => s.Urun).OrderByDescending(s => s.Tarih).ThenByDescending(s => s.Id)
                           .Take(adet).ToListAsync(), await sorgu.CountAsync());
    }

    public async Task<string?> SatisEkle(string kullaniciId, int urunId, DateOnly tarih, int adet,
                                         decimal? birimFiyat, bool stoktanDus, bool kasayaYaz)
    {
        if (adet <= 0) return "Adet 0'dan büyük olmalı.";
        if (birimFiyat <= 0) return "Fiyat 0'dan büyük olmalı.";
        if (tarih > DateOnly.FromDateTime(DateTime.Today)) return "İleri tarihli satış girilemez.";

        await using var db = await fabrika.CreateDbContextAsync();
        var urun = await db.Urunler.SingleOrDefaultAsync(u => u.Id == urunId && u.KullaniciId == kullaniciId);
        if (urun is null) return "Ürün seçin.";
        if (stoktanDus)
        {
            if (urun.MevcutStok < adet)
                return $"Stokta {urun.MevcutStok} adet var. Stoğu güncelleyin ya da \"stoktan düş\" seçimini kaldırın.";
            StokDegistir(urun, urun.MevcutStok - adet, HareketTuru.Satis, Yapan);
        }
        // Fiyat verilmediyse (kasiyer) ürünün kendi satış fiyatı geçerlidir.
        var satis = new Satis { UrunId = urunId, Tarih = tarih, Adet = adet, BirimFiyat = birimFiyat ?? urun.SatisFiyati, Kim = Yapan };
        db.Satislar.Add(satis);
        if (kasayaYaz)
            db.Kasa.Add(new KasaHareketi
            {
                KullaniciId = kullaniciId, Zaman = DateTime.Now, Tur = KasaTuru.Satis, KasaTutar = satis.Adet * satis.BirimFiyat,
                Kim = Yapan, Satis = satis, Aciklama = Kisalt($"{urun.Ad}, {adet:N0} adet")
            });
        await db.SaveChangesAsync();
        return null;
    }

    public async Task SatisSil(string kullaniciId, int id)
    {
        await using var db = await fabrika.CreateDbContextAsync();
        // Yanlış girilen satış kasadan da geri alınır.
        await using var islem = await db.Database.BeginTransactionAsync();
        await db.Kasa.Where(k => k.SatisId == id && k.KullaniciId == kullaniciId).ExecuteDeleteAsync();
        await db.Satislar.Where(s => s.Id == id && s.Urun!.KullaniciId == kullaniciId).ExecuteDeleteAsync();
        await islem.CommitAsync();
    }

    // ---------- Ayarlar ----------
    public async Task<ApplicationUser> KullaniciGetir(string kullaniciId)
    {
        await using var db = await fabrika.CreateDbContextAsync();
        return await db.Users.AsNoTracking().SingleAsync(u => u.Id == kullaniciId);
    }

    public async Task AyarKaydet(string kullaniciId, double a, double b, double c, int kapsamaGun)
    {
        await using var db = await fabrika.CreateDbContextAsync();
        await db.Users.Where(u => u.Id == kullaniciId).ExecuteUpdateAsync(s => s
            .SetProperty(u => u.HizmetA, a).SetProperty(u => u.HizmetB, b)
            .SetProperty(u => u.HizmetC, c).SetProperty(u => u.KapsamaGun, kapsamaGun));
    }

    // ---------- Hesap ----------
    public async Task<AnalizSonucu> AnalizEt(string kullaniciId, DateOnly? bugun = null)
        => Hesapla(await GirdiGetir(kullaniciId, bugun), await KullaniciGetir(kullaniciId));

    /// <summary>
    /// Son 12 TAM ayı kullanır. İçinde bulunulan ay yarım olduğu için hesaba katılmaz.
    /// İşletmenin verisi daha yeniyse ilk satış ayından başlar.
    /// Trend ve ölü stok, bugüne göre değil girilmiş SON SATIŞ tarihine göre bakılır:
    /// satışlar birkaç gündür girilmediyse bütün ürünler "yavaşlıyor" görünmesin.
    /// </summary>
    public async Task<AnalizGirdisi> GirdiGetir(string kullaniciId, DateOnly? bugun = null)
    {
        var gun = bugun ?? DateOnly.FromDateTime(DateTime.Today);
        var buAy = new DateOnly(gun.Year, gun.Month, 1);

        await using var db = await fabrika.CreateDbContextAsync();
        var urunler = await db.Urunler.AsNoTracking().Where(u => u.KullaniciId == kullaniciId).OrderBy(u => u.Ad).ToListAsync();
        var tarihler = await db.Satislar.Where(s => s.Urun!.KullaniciId == kullaniciId)
            .GroupBy(s => s.UrunId).Select(g => new { g.Key, Ilk = g.Min(x => x.Tarih), Son = g.Max(x => x.Tarih) }).ToListAsync();
        if (tarihler.Count == 0) return new(urunler, [], [], [], null, null, 0, null, null, gun);

        var ilkSatis = tarihler.Min(t => t.Ilk);
        var sonSatis = tarihler.Max(t => t.Son);
        var bas = buAy.AddMonths(-EnFazlaAy);
        var ilkAy = new DateOnly(ilkSatis.Year, ilkSatis.Month, 1);
        if (ilkAy > bas) bas = ilkAy;
        var aySayisi = Math.Max(0, AyNo(buAy) - AyNo(bas));

        // Trend pencereleri: son 30 gün ve ondan önceki en çok 180 gün
        var son30Bas = sonSatis.AddDays(-29);
        var oncekiBas = son30Bas.AddDays(-180);
        if (ilkSatis > oncekiBas) oncekiBas = ilkSatis;
        var oncekiGun = Math.Max(0, son30Bas.DayNumber - oncekiBas.DayNumber);

        // Mevsim ve isabet için en çok 36 ay geriye gidilir
        var uzunBas = buAy.AddMonths(-UzunAy);
        if (ilkAy > uzunBas) uzunBas = ilkAy;
        var uzunSayi = Math.Max(0, AyNo(buAy) - AyNo(uzunBas));

        var okunacak = oncekiBas < uzunBas ? oncekiBas : uzunBas;
        var satislar = (await db.Satislar.AsNoTracking()
            .Where(s => s.Urun!.KullaniciId == kullaniciId && s.Tarih >= okunacak)
            .Select(s => new { s.UrunId, s.Tarih, s.Adet, s.BirimFiyat }).ToListAsync())
            .ToLookup(s => s.UrunId);

        var veriler = new List<UrunVerisi>();
        var trendler = new Dictionary<int, Trend>();
        foreach (var u in urunler)
        {
            var uzun = new int[uzunSayi];
            decimal ciro = 0;
            int son30 = 0, onceki = 0;
            foreach (var s in satislar[u.Id])
            {
                if (s.Tarih >= uzunBas && s.Tarih < buAy) uzun[AyNo(s.Tarih) - AyNo(uzunBas)] += s.Adet;
                if (s.Tarih >= bas && s.Tarih < buAy) ciro += s.Adet * s.BirimFiyat;
                if (s.Tarih >= son30Bas) son30 += s.Adet;
                else if (s.Tarih >= oncekiBas) onceki += s.Adet;
            }
            trendler[u.Id] = TalepAnalizi.TrendBul(son30, onceki, oncekiGun);
            // Yoldaki sipariş eldeki stok gibi sayılır, yoksa aynı ürün iki kez sipariş edilir.
            veriler.Add(new(u.Kod, u.Ad, ciro, uzun[Math.Max(0, uzunSayi - EnFazlaAy)..], u.TedarikGun,
                             u.MevcutStok + u.YoldakiStok, u.KoliAdedi, u.MinSiparis, u.Mevsim, uzun));
        }
        return new(urunler, veriler, tarihler.ToDictionary(t => t.Key, t => t.Son), trendler,
                   bas, buAy.AddDays(-1), aySayisi, ilkSatis, sonSatis, gun);
    }

    public static AnalizSonucu Hesapla(AnalizGirdisi g, ApplicationUser ayar)
    {
        var sonuclar = g.AySayisi < EnAzAy ? [] : StokHesaplayici.Hesapla(g.Veriler, new HesapAyarlari
        {
            ZDegeriA = ZTablosu[ayar.HizmetA], ZDegeriB = ZTablosu[ayar.HizmetB], ZDegeriC = ZTablosu[ayar.HizmetC],
            SiparisKapsamaGun = ayar.KapsamaGun
        }, g.Bugun).ToDictionary(s => s.Kod);

        var gecmisYeterli = g.IlkSatis is not null && g.SonSatis!.Value.DayNumber - g.IlkSatis.Value.DayNumber >= TalepAnalizi.OluGun;
        var liste = g.Urunler.Select((u, i) =>
        {
            DateOnly? son = g.SonSatislar.TryGetValue(u.Id, out var t) ? t : null;
            var durmus = gecmisYeterli && (son is null || son <= g.SonSatis!.Value.AddDays(-TalepAnalizi.OluGun));
            return new UrunDurumu(u, sonuclar.GetValueOrDefault(u.Kod), g.Veriler.Count > i ? g.Veriler[i].AylikSatis : [],
                                  son, g.Trendler.GetValueOrDefault(u.Id), durmus, g.Bugun);
        }).OrderByDescending(u => u.Sonuc is not null).ThenBy(u => u.Sonuc?.Abc).ThenBy(u => u.Urun.Ad).ToList();
        return new(liste, g.Baslangic, g.Bitis, g.AySayisi, g.SonSatis, ayar.KapsamaGun);
    }

    // ---------- Karar araçları ----------
    /// <summary>Alış fiyatı girilmemiş üründe kâr bilinmez, satış fiyatının %20'si varsayılır.</summary>
    public const double VarsayilanKarOrani = .20;

    public static ButcePlani ButcePlanla(AnalizSonucu analiz, decimal butce, int siparisAraligi)
        => ButcePlanlayici.Planla(analiz.Siparisler.Select(u =>
        {
            var t = u.Sonuc!.Tahmin;
            var gelis = u.Bugun.AddDays(u.Urun.TedarikGun);
            var kalan = Math.Max(0, u.Sonuc.MevcutStok - t.Talep(u.Bugun, u.Urun.TedarikGun));
            var kar = u.Urun.AlisFiyati is { } a ? (double)(u.Urun.SatisFiyati - a) : (double)u.Urun.SatisFiyati * VarsayilanKarOrani;
            return new ButceKalemi(u.Urun.Kod, u.Siparis, u.Urun.KoliAdedi, u.Urun.MinSiparis, u.Maliyet, kar,
                                   kalan, t.Talep(gelis, siparisAraligi), t.Sapma(gelis, siparisAraligi));
        }).ToList(), butce);

    public async Task<IsabetSonucu?> IsabetOlc(string kullaniciId)
    {
        var g = await GirdiGetir(kullaniciId);
        return TahminIsabeti.Olc(g.Veriler.Select(v => new UrunGecmisi(v.Kod, v.Ad, v.UzunGecmis!, v.Mevsim)).ToList(),
                                 new DateOnly(g.Bugun.Year, g.Bugun.Month, 1));
    }

    private static int AyNo(DateOnly t) => t.Year * 12 + t.Month;
}
