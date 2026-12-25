using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using StokPusula.Data;

namespace StokPusula.Servisler;

public record AktarimSonucu(int Urun, int Satis, List<string> Hatalar);

/// <summary>Excel şablonu, veri yükleme, sipariş listesi ve örnek veri.</summary>
public class ExcelServisi(IDbContextFactory<ApplicationDbContext> fabrika, StokServisi stok)
{
    public const long EnBuyukDosya = 5 * 1024 * 1024;
    private const int EnFazlaSatir = 100_000;
    private static readonly string[] UrunBaslik = ["Kod", "Ad", "MevcutStok", "TedarikGun", "SatisFiyati"];
    /// <summary>Zorunlu olmayan sütunlar. Sütun ya da hücre boşsa üründeki eski bilgi korunur.</summary>
    private static readonly string[] EkBaslik = ["AlisFiyati", "Tedarikci", "KoliAdedi", "MinSiparis"];
    private static readonly string[] SatisBaslik = ["Kod", "Tarih", "Adet", "BirimFiyat"];

    public byte[] Sablon()
    {
        using var wb = new XLWorkbook();
        var u = Sayfa(wb, "Urunler", [.. UrunBaslik, .. EkBaslik]);
        u.Cell(2, 1).Value = "ORNEK-1"; u.Cell(2, 2).Value = "Örnek ürün (bu satırı silin)";
        u.Cell(2, 3).Value = 40; u.Cell(2, 4).Value = 14; u.Cell(2, 5).Value = 125.50;
        u.Cell(2, 6).Value = 90; u.Cell(2, 7).Value = "Örnek Toptan"; u.Cell(2, 8).Value = 12; u.Cell(2, 9).Value = 24;
        var s = Sayfa(wb, "Satislar", SatisBaslik);
        s.Cell(2, 1).Value = "ORNEK-1"; s.Cell(2, 2).Value = DateTime.Today.AddMonths(-1);
        s.Cell(2, 3).Value = 5; s.Cell(2, 4).Value = 125.50;
        s.Column(2).Style.DateFormat.Format = "dd.MM.yyyy";
        return Kaydet(wb);
    }

    public async Task<byte[]> SiparisListesi(string kullaniciId)
    {
        var analiz = await stok.AnalizEt(kullaniciId);
        using var wb = new XLWorkbook();
        var ws = Sayfa(wb, "Siparis Listesi",
            ["Tedarikçi", "Kod", "Ürün", "Sınıf", "Eldeki", "Yolda", "Sipariş Noktası", "Önerilen Sipariş", "Koli", "Tahmini Tutar (TL)"]);
        var r = 2;
        foreach (var x in analiz.Siparisler.OrderBy(x => x.Urun.Tedarikci).ThenBy(x => x.Urun.Ad))
        {
            ws.Cell(r, 1).Value = x.Urun.Tedarikci; ws.Cell(r, 2).Value = x.Urun.Kod; ws.Cell(r, 3).Value = x.Urun.Ad;
            ws.Cell(r, 4).Value = x.Sonuc!.Sinif; ws.Cell(r, 5).Value = x.Urun.MevcutStok; ws.Cell(r, 6).Value = x.Urun.YoldakiStok;
            ws.Cell(r, 7).Value = x.Sonuc.SiparisNoktasi; ws.Cell(r, 8).Value = x.Siparis;
            if (x.Urun.KoliAdedi > 1) ws.Cell(r, 9).Value = x.Siparis / x.Urun.KoliAdedi;
            ws.Cell(r++, 10).Value = x.SiparisTutari;
        }
        ws.Column(10).Style.NumberFormat.Format = "#,##0.00";
        ws.Columns().AdjustToContents();
        return Kaydet(wb);
    }

    /// <summary>Tek bir satırda bile hata varsa hiçbir şey kaydedilmez.</summary>
    public async Task<AktarimSonucu> Yukle(string kullaniciId, Stream dosya, bool eskiSatislariSil)
    {
        var hatalar = new List<string>();
        XLWorkbook wb;
        try { wb = new XLWorkbook(dosya); }
        catch (Exception) { return new(0, 0, ["Dosya açılamadı. Şifresiz bir .xlsx dosyası yükleyin."]); }

        using (wb)
        {
            if (!wb.TryGetWorksheet("Urunler", out var wsU) || !wb.TryGetWorksheet("Satislar", out var wsS))
                return new(0, 0, ["Dosyada \"Urunler\" ve \"Satislar\" sayfaları olmalı. Şablonu indirip kullanın."]);
            foreach (var (ws, baslik) in new[] { (wsU, UrunBaslik), (wsS, SatisBaslik) })
                for (var i = 0; i < baslik.Length; i++)
                    if (!ws.Cell(1, i + 1).GetString().Trim().Equals(baslik[i], StringComparison.OrdinalIgnoreCase))
                        hatalar.Add($"{ws.Name} sayfası, {i + 1}. sütun başlığı \"{baslik[i]}\" olmalı.");
            if (hatalar.Count > 0) return new(0, 0, hatalar);
            if ((wsU.LastRowUsed()?.RowNumber() ?? 1) + (wsS.LastRowUsed()?.RowNumber() ?? 1) > EnFazlaSatir)
                return new(0, 0, [$"Dosyada en fazla {EnFazlaSatir:N0} satır olabilir."]);

            await using var db = await fabrika.CreateDbContextAsync();
            var urunler = await db.Urunler.Where(u => u.KullaniciId == kullaniciId).ToDictionaryAsync(u => u.Kod);
            var gorulen = new HashSet<string>();
            var ek = wsU.Row(1).CellsUsed().Where(c => c.Address.ColumnNumber > UrunBaslik.Length)
                .GroupBy(c => c.GetString().Trim(), StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.First().Address.ColumnNumber, StringComparer.OrdinalIgnoreCase);

            foreach (var row in wsU.RowsUsed().Skip(1))
            {
                var yer = $"Urunler, satır {row.RowNumber()}";
                var kod = StokServisi.KodDuzelt(row.Cell(1).GetString());
                var ad = row.Cell(2).GetString().Trim();
                if (kod == "" && ad == "") continue;
                if (kod is "" or { Length: > 40 }) { hatalar.Add($"{yer}: Kod boş veya 40 karakterden uzun."); continue; }
                if (!gorulen.Add(kod)) { hatalar.Add($"{yer}: \"{kod}\" kodu dosyada iki kez geçiyor."); continue; }
                if (ad is "" or { Length: > 150 }) { hatalar.Add($"{yer}: Ad boş veya 150 karakterden uzun."); continue; }
                if (!row.Cell(3).TryGetValue(out int mevcut) || mevcut is < 0 or > 10_000_000)
                { hatalar.Add($"{yer}: MevcutStok 0 veya daha büyük tam sayı olmalı."); continue; }
                if (!row.Cell(4).TryGetValue(out int tedarik) || tedarik is < 1 or > 365)
                { hatalar.Add($"{yer}: TedarikGun 1 ile 365 arasında olmalı."); continue; }
                if (!row.Cell(5).TryGetValue(out decimal fiyat) || fiyat is <= 0 or > 100_000_000)
                { hatalar.Add($"{yer}: SatisFiyati 0'dan büyük olmalı."); continue; }

                IXLCell? Ek(string baslik) => ek.TryGetValue(baslik, out var n) && !row.Cell(n).IsEmpty() ? row.Cell(n) : null;
                decimal alis = 0; int koli = 1, min = 0;
                if (Ek("AlisFiyati") is { } h1 && (!h1.TryGetValue(out alis) || alis is <= 0 or > 100_000_000))
                { hatalar.Add($"{yer}: AlisFiyati 0'dan büyük olmalı."); continue; }
                if (Ek("KoliAdedi") is { } h2 && (!h2.TryGetValue(out koli) || koli is < 1 or > 1_000_000))
                { hatalar.Add($"{yer}: KoliAdedi en az 1 olmalı."); continue; }
                if (Ek("MinSiparis") is { } h3 && (!h3.TryGetValue(out min) || min is < 0 or > 1_000_000))
                { hatalar.Add($"{yer}: MinSiparis 0 veya daha büyük olmalı."); continue; }
                var tedarikci = Ek("Tedarikci")?.GetString().Trim();
                if (tedarikci?.Length > 100) { hatalar.Add($"{yer}: Tedarikci 100 karakterden uzun."); continue; }

                if (!urunler.TryGetValue(kod, out var urun))
                    db.Urunler.Add(urunler[kod] = urun = new Urun { KullaniciId = kullaniciId, Kod = kod });
                StokServisi.StokDegistir(urun, mevcut, HareketTuru.ExcelYukleme, stok.Yapan);
                (urun.Ad, urun.TedarikGun, urun.SatisFiyati) = (ad, tedarik, fiyat);
                if (alis > 0) urun.AlisFiyati = alis;
                if (tedarikci is not null) urun.Tedarikci = tedarikci;
                if (Ek("KoliAdedi") is not null) urun.KoliAdedi = koli;
                if (Ek("MinSiparis") is not null) urun.MinSiparis = min;
            }

            var bugun = DateOnly.FromDateTime(DateTime.Today);
            var satis = 0;
            foreach (var row in wsS.RowsUsed().Skip(1))
            {
                var yer = $"Satislar, satır {row.RowNumber()}";
                var kod = StokServisi.KodDuzelt(row.Cell(1).GetString());
                if (kod == "") { hatalar.Add($"{yer}: Kod boş."); continue; }
                if (!urunler.TryGetValue(kod, out var urun))
                { hatalar.Add($"{yer}: \"{kod}\" kodlu ürün yok. Önce Urunler sayfasına ekleyin."); continue; }
                if (!row.Cell(2).TryGetValue(out DateTime t) || t.Year < 2000 || DateOnly.FromDateTime(t) > bugun)
                { hatalar.Add($"{yer}: Tarih geçersiz veya ileri tarihli."); continue; }
                if (!row.Cell(3).TryGetValue(out int adet) || adet is < 1 or > 10_000_000)
                { hatalar.Add($"{yer}: Adet 0'dan büyük tam sayı olmalı."); continue; }
                var fiyat = urun.SatisFiyati;
                if (!row.Cell(4).IsEmpty() && (!row.Cell(4).TryGetValue(out fiyat) || fiyat is <= 0 or > 100_000_000))
                { hatalar.Add($"{yer}: BirimFiyat 0'dan büyük olmalı."); continue; }
                db.Satislar.Add(new Satis { Urun = urun, Tarih = DateOnly.FromDateTime(t), Adet = adet, BirimFiyat = fiyat });
                satis++;
            }

            if (hatalar.Count > 0) return new(0, 0, hatalar);
            await using var islem = await db.Database.BeginTransactionAsync();
            if (eskiSatislariSil)
                await db.Satislar.Where(s => s.Urun!.KullaniciId == kullaniciId).ExecuteDeleteAsync();
            await db.SaveChangesAsync();
            await islem.CommitAsync();
            return new(gorulen.Count, satis, []);
        }
    }

    /// <summary>Boş hesabı denemek için kurgusal bir hırdavatçının 12 aylık verisi.</summary>
    public async Task<string?> OrnekVeriYukle(string kullaniciId)
    {
        await using var db = await fabrika.CreateDbContextAsync();
        if (await db.Urunler.AnyAsync(u => u.KullaniciId == kullaniciId))
            return "Örnek veri yalnızca boş hesaba yüklenir.";

        // Kod, ad, satış fiyatı, alış fiyatı, aylık satış, dalgalanma (0-1), eldeki, tedarik günü, tedarikçi, koli, minimum
        (string, string, decimal, decimal, int, double, int, int, string, int, int)[] liste =
        [
            ("MTK-01", "Akülü matkap 18V", 2450, 1850, 42, .15, 18, 14, "Demir Toptan", 5, 0),
            ("VID-40", "Vida seti 4x40 (200'lü)", 85, 52, 310, .12, 420, 7, "Demir Toptan", 50, 100),
            ("BOY-15", "İç cephe boyası 15 L", 1350, 980, 60, .45, 95, 10, "Renk Boya", 1, 0),
            ("SLK-28", "Şeffaf silikon 280 ml", 95, 58, 220, .20, 60, 7, "Renk Boya", 24, 48),
            ("AMP-09", "LED ampul 9 W", 60, 34, 260, .10, 510, 10, "Işık Elektrik", 100, 0),
            ("KLT-50", "Asma kilit 50 mm", 180, 110, 48, .25, 70, 21, "Demir Toptan", 12, 0),
            ("BNT-45", "Koli bandı 45 mm", 45, 26, 190, .18, 0, 5, "Renk Boya", 36, 0),
            ("HRT-20", "Bahçe hortumu 20 m", 620, 430, 30, 1.0, 12, 14, "Demir Toptan", 1, 0),
            ("ISI-20", "Elektrikli ısıtıcı 2000 W", 1100, 790, 28, 1.0, 9, 21, "Işık Elektrik", 4, 0),
            ("PRZ-04", "Dörtlü grup priz", 210, 135, 75, .22, 130, 10, "Işık Elektrik", 20, 0),
            ("CKC-16", "Çekiç 16 oz", 260, 165, 22, .30, 210, 14, "Demir Toptan", 6, 0),
            ("ZMP-80", "Zımpara 80 kum", 18, 9, 240, .35, 150, 7, "Renk Boya", 100, 0),
            ("FNR-01", "El feneri (eski model)", 240, 160, 14, .30, 65, 14, "Işık Elektrik", 10, 0),
        ];
        var buAy = new DateOnly(DateTime.Today.Year, DateTime.Today.Month, 1);
        var rastgele = new Random(2026);
        foreach (var (kod, ad, fiyat, alis, ort, dalga, eldeki, gun, tedarikci, koli, min) in liste)
        {
            var urun = new Urun { KullaniciId = kullaniciId, Kod = kod, Ad = ad, SatisFiyati = fiyat, AlisFiyati = alis,
                TedarikGun = gun, Tedarikci = tedarikci, KoliAdedi = koli, MinSiparis = min };
            StokServisi.StokDegistir(urun, eldeki, HareketTuru.Acilis, stok.Yapan);
            db.Urunler.Add(urun);
            for (var a = 12; a >= 1; a--)
            {
                var ay = buAy.AddMonths(-a);
                var mevsim = kod switch
                {
                    "HRT-20" => ay.Month is >= 5 and <= 8 ? 2.6 : 0.15,
                    "ISI-20" => ay.Month is >= 11 or <= 1 ? 3.2 : 0.1,
                    "FNR-01" when a <= 5 => 0,                 // satışı durmuş ürün
                    "PRZ-04" when a == 1 => 1.6,               // hızlanan ürün
                    "CKC-16" when a == 1 => 0.4,               // yavaşlayan ürün
                    _ => 1 + dalga * (rastgele.NextDouble() * 2 - 1)
                };
                var kalan = (int)Math.Round(ort * mevsim);
                foreach (var g in new[] { 5, 12, 19, 26 })
                {
                    var adet = g == 26 ? kalan : Math.Min(kalan, (int)Math.Round(ort * mevsim / 4));
                    kalan -= adet;
                    if (adet > 0)
                        db.Satislar.Add(new Satis { Urun = urun, Tarih = ay.AddDays(g - 1), Adet = adet, BirimFiyat = fiyat });
                }
            }
        }
        await db.SaveChangesAsync();
        return null;
    }

    private static IXLWorksheet Sayfa(XLWorkbook wb, string ad, string[] baslik)
    {
        var ws = wb.AddWorksheet(ad);
        for (var i = 0; i < baslik.Length; i++) ws.Cell(1, i + 1).Value = baslik[i];
        ws.Row(1).Style.Font.Bold = true;
        ws.SheetView.FreezeRows(1);
        ws.Columns(1, baslik.Length).Width = 18;
        return ws;
    }

    private static byte[] Kaydet(XLWorkbook wb)
    {
        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }
}
