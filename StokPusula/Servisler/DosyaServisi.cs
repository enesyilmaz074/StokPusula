using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using StokPusula.Data;

namespace StokPusula.Servisler;

/// <summary>Bir sayfa: başlık satırı ve veri satırları. Hücre metin, double ya da DateTime olur.</summary>
public record Tablo(string Ad, int BaslikSatiri, string[] Basliklar, List<object?[]> Satirlar);
public record Alan(string Ad, string Etiket, bool Zorunlu, string[] Ipuclari);
public record SatisSatiri(string Kod, string Ad, DateOnly Tarih, int Adet, decimal? Fiyat);
public record UrunSatiri(string Kod, string Ad, int? Stok, decimal? Satis, decimal? Alis, string? Tedarikci, int? Koli, int? Min, int? Gun);

/// <summary>Okunan ama henüz kaydedilmeyen dosya. Kullanıcı özeti görüp onaylar.</summary>
public record Hazirlik(List<SatisSatiri> Satislar, List<UrunSatiri> Urunler, List<string> Atlanan, int AtlananSayisi,
                       int YeniUrun, int Cakisan, DateOnly? Bas, DateOnly? Son)
{
    public int Hazir => Satislar.Count + Urunler.Count;
}

/// <summary>Herhangi bir programdan alınmış Excel veya CSV dosyasını, sütunları eşleştirerek içeri alır.</summary>
public class DosyaServisi(IDbContextFactory<ApplicationDbContext> fabrika, StokServisi stok)
{
    public const long EnBuyuk = 10 * 1024 * 1024;
    private const int EnFazlaSatir = 200_000;
    private static readonly CultureInfo Tr = new("tr-TR");

    public static readonly Alan[] SatisAlanlari =
    [
        new("Kod", "Ürün kodu", false, ["stok kodu", "ürün kodu", "malzeme kodu", "barkod", "kod", "sku", "stockcode"]),
        new("Ad", "Ürün adı", false, ["ürün adı", "stok adı", "malzeme adı", "ürün", "açıklama", "mal hizmet", "cinsi", "description"]),
        new("Tarih", "Satış tarihi", true, ["fatura tarihi", "satış tarihi", "işlem tarihi", "tarih", "invoicedate", "date"]),
        new("Adet", "Satılan adet", true, ["miktar", "adet", "satış miktarı", "quantity", "mik."]),
        new("Fiyat", "Birim fiyat", false, ["birim fiyat", "satış fiyatı", "fiyat", "price"]),
        new("Tutar", "Satır tutarı", false, ["satır tutarı", "net tutar", "toplam tutar", "tutar", "toplam", "amount"]),
    ];
    public static readonly Alan[] UrunAlanlari =
    [
        new("Kod", "Ürün kodu", false, ["stok kodu", "ürün kodu", "malzeme kodu", "barkod", "kod", "sku", "stockcode"]),
        new("Ad", "Ürün adı", false, ["ürün adı", "stok adı", "malzeme adı", "ürün", "açıklama", "cinsi", "description"]),
        new("Stok", "Eldeki stok", false, ["stok miktarı", "mevcut stok", "eldeki", "kalan", "bakiye", "mevcut", "miktar", "stok"]),
        new("Satis", "Satış fiyatı", false, ["satış fiyatı", "satış", "fiyat"]),
        new("Alis", "Alış fiyatı", false, ["alış fiyatı", "maliyet", "alış"]),
        new("Tedarikci", "Tedarikçi", false, ["tedarikçi", "firma", "cari", "marka"]),
        new("Koli", "Koli adedi", false, ["koli içi", "koli adedi", "paket", "koli"]),
        new("Min", "Minimum sipariş", false, ["minimum sipariş", "min sipariş"]),
        new("Gun", "Tedarik süresi (gün)", false, ["tedarik süresi", "termin", "temin"]),
    ];
    public static Alan[] Alanlar(bool satis) => satis ? SatisAlanlari : UrunAlanlari;

    // ---------- Okuma ----------
    public static List<Tablo> Oku(string ad, byte[] veri)
    {
        var uzanti = Path.GetExtension(ad).ToLowerInvariant();
        if (uzanti is ".csv" or ".txt") return CsvOku(veri) is { } t ? [t] : throw new InvalidDataException("Dosyada tablo bulunamadı.");
        if (uzanti != ".xlsx") throw new InvalidDataException("Yalnızca .xlsx ve .csv dosyaları okunur. Eski .xls dosyasını Excel'de açıp .xlsx olarak kaydet.");
        XLWorkbook wb;
        try { wb = new XLWorkbook(new MemoryStream(veri)); }
        catch (Exception) { throw new InvalidDataException("Dosya açılamadı. Şifreli ya da bozuk olabilir."); }
        using (wb)
        {
            var sonuc = new List<Tablo>();
            foreach (var ws in wb.Worksheets)
            {
                var alan = ws.RangeUsed();
                if (alan is null) continue;
                if (alan.RowCount() > EnFazlaSatir) throw new InvalidDataException($"Dosyada en fazla {EnFazlaSatir:N0} satır olabilir.");
                var satirlar = alan.Rows().Select(r => r.Cells(1, Math.Min(alan.ColumnCount(), 100)).Select(Deger).ToArray()).ToList();
                if (TabloYap(ws.Name, satirlar, alan.FirstRow().RowNumber()) is { } t) sonuc.Add(t);
            }
            return sonuc.Count > 0 ? sonuc : throw new InvalidDataException("Dosyada tablo bulunamadı.");
        }
    }

    private static object? Deger(IXLCell c)
    {
        var d = c.HasFormula ? c.CachedValue : c.Value;
        return d.IsBlank || d.IsError ? null : d.IsNumber ? d.GetNumber() : d.IsDateTime ? d.GetDateTime() : d.ToString(CultureInfo.InvariantCulture);
    }

    private static Tablo? CsvOku(byte[] veri)
    {
        // Türkçe programlar çoğunlukla Windows-1254 yazar. UTF-8 olarak okunamıyorsa ona geçilir.
        string metin;
        try { metin = new UTF8Encoding(false, true).GetString(veri); }
        catch (DecoderFallbackException) { metin = Encoding.GetEncoding(1254).GetString(veri); }
        metin = metin.TrimStart('\uFEFF');
        var bas = string.Join('\n', metin.Split('\n').Take(10));
        var ayrac = new[] { ';', '\t', ',' }.MaxBy(a => bas.Count(c => c == a));

        var satirlar = new List<object?[]>(); var satir = new List<object?>(); var h = new StringBuilder(); var tirnak = false;
        void Hucre() { var x = h.ToString().Trim(); satir.Add(x == "" ? null : x); h.Clear(); }
        void Satir() { Hucre(); satirlar.Add([.. satir]); satir.Clear(); if (satirlar.Count > EnFazlaSatir) throw new InvalidDataException($"Dosyada en fazla {EnFazlaSatir:N0} satır olabilir."); }
        for (var i = 0; i < metin.Length; i++)
        {
            var c = metin[i];
            if (tirnak) { if (c != '"') h.Append(c); else if (i + 1 < metin.Length && metin[i + 1] == '"') { h.Append('"'); i++; } else tirnak = false; }
            else if (c == '"' && string.IsNullOrWhiteSpace(h.ToString())) { h.Clear(); tirnak = true; }
            else if (c == ayrac) Hucre();
            else if (c == '\n') Satir();
            else if (c != '\r') h.Append(c);
        }
        if (h.Length > 0 || satir.Count > 0) Satir();
        return TabloYap("CSV", satirlar, 1);
    }

    /// <summary>Raporların tepesindeki firma adı, tarih aralığı gibi satırları atlayıp başlık satırını bulur.</summary>
    private static Tablo? TabloYap(string ad, List<object?[]> satirlar, int ilkSatirNo)
    {
        var ipuclari = SatisAlanlari.Concat(UrunAlanlari).SelectMany(a => a.Ipuclari).ToHashSet();
        var aday = satirlar.Take(30).Select((r, i) => (i, Metin: r.Count(x => x is string),
            Tanidik: r.OfType<string>().Count(x => ipuclari.Contains(Sade(x))))).Where(x => x.Metin >= 2)
            .OrderByDescending(x => x.Tanidik).ThenByDescending(x => x.Metin).ThenBy(x => x.i).ToList();
        if (aday.Count == 0) return null;
        var b = aday[0].i;
        var genislik = satirlar.Skip(b).Max(r => r.Length);
        var baslik = Enumerable.Range(0, genislik).Select(i => i < satirlar[b].Length ? satirlar[b][i]?.ToString()?.Trim() ?? "" : "").ToArray();
        var veri = satirlar.Skip(b + 1).Select(r => r.Length == genislik ? r : [.. r, .. new object?[genislik - r.Length]]).ToList();
        while (veri.Count > 0 && veri[^1].All(x => x is null)) veri.RemoveAt(veri.Count - 1);
        return veri.Count == 0 ? null : new(ad, ilkSatirNo + b, baslik, veri);
    }

    private static string Sade(string x) => x.Trim().ToLower(Tr).Replace('_', ' ').Replace("/", " ");

    // ---------- Eşleştirme ----------
    /// <summary>Başlıklardan tahmin: önce tam eşleşme, sonra içinde geçme. Bir sütun iki alana verilmez.</summary>
    public static Dictionary<string, int> Tahmin(Tablo t, bool satis)
    {
        var sonuc = new Dictionary<string, int>();
        foreach (var tam in new[] { true, false })
            foreach (var a in Alanlar(satis))
            {
                if (sonuc.ContainsKey(a.Ad)) continue;
                foreach (var ipucu in a.Ipuclari)
                {
                    var i = Array.FindIndex(t.Basliklar, b => b != "" && (tam ? Sade(b) == ipucu : Sade(b).Contains(ipucu)));
                    if (i < 0 || sonuc.ContainsValue(i)) continue;
                    sonuc[a.Ad] = i;
                    break;
                }
            }
        return sonuc;
    }

    private static string Imza(Tablo t) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\u001F', t.Basliklar.Select(Sade)))));
    private static string TurAdi(bool satis) => satis ? "satis" : "urun";

    /// <summary>Aynı başlıklı dosya daha önce eşleştirildiyse o eşleştirme döner.</summary>
    public async Task<Dictionary<string, int>?> Hatirla(string isletme, Tablo t, bool satis)
    {
        await using var db = await fabrika.CreateDbContextAsync();
        var (imza, tur) = (Imza(t), TurAdi(satis));
        var e = await db.Eslesmeler.AsNoTracking().SingleOrDefaultAsync(x => x.KullaniciId == isletme && x.Tur == tur && x.Imza == imza);
        return e is null ? null : JsonSerializer.Deserialize<Dictionary<string, int>>(e.Json);
    }

    // ---------- Hazırlık: hiçbir şey kaydetmez ----------
    public async Task<(Hazirlik? Sonuc, string? Hata)> Hazirla(string isletme, Tablo t, bool satis, Dictionary<string, int> es)
    {
        foreach (var a in Alanlar(satis))
            if (a.Zorunlu && !es.ContainsKey(a.Ad)) return (null, $"\"{a.Etiket}\" sütununu seç.");
        if (!es.ContainsKey("Kod") && !es.ContainsKey("Ad")) return (null, "Ürün kodu veya ürün adı sütunundan en az birini seç.");
        if (!satis && es.Count(x => x.Key is not ("Kod" or "Ad")) == 0) return (null, "Güncellenecek en az bir sütun seç (stok, fiyat gibi).");
        if (es.Values.Distinct().Count() != es.Count) return (null, "Aynı sütunu iki alana seçtin.");

        await using var db = await fabrika.CreateDbContextAsync();
        var bul = new UrunBulucu(await db.Urunler.AsNoTracking().Where(u => u.KullaniciId == isletme).ToListAsync());
        var bugun = DateOnly.FromDateTime(DateTime.Today);
        var satislar = new List<SatisSatiri>(); var urunler = new List<UrunSatiri>(); var atlanan = new List<string>();
        var yeni = new HashSet<string>(); var gorulen = new HashSet<string>(); var atlananSayi = 0;

        for (var i = 0; i < t.Satirlar.Count; i++)
        {
            var r = t.Satirlar[i];
            if (r.All(x => x is null)) continue;
            object? H(string alan) => es.TryGetValue(alan, out var n) && n < r.Length ? r[n] : null;
            void Atla(string neden) { atlananSayi++; if (atlanan.Count < 50) atlanan.Add($"Satır {t.BaslikSatiri + 1 + i}: {neden}"); }

            var kod = StokServisi.KodDuzelt(Yazi(H("Kod"))); var ad = Yazi(H("Ad"));
            if (kod == "" && ad == "") { Atla("ürün kodu ve adı boş"); continue; }
            if (kod.Length > 40 || ad.Length > 150) { Atla("ürün kodu veya adı çok uzun"); continue; }
            var urun = bul.Bul(kod, ad);
            var anahtar = urun?.Kod ?? (kod != "" ? kod : UrunBulucu.AdAnahtari(ad));

            if (satis)
            {
                if (TarihOku(H("Tarih")) is not { } tarih) { Atla("tarih okunamadı"); continue; }
                if (tarih > bugun || tarih.Year < 2000) { Atla($"tarih geçersiz ({tarih:dd.MM.yyyy})"); continue; }
                if (SayiOku(H("Adet")) is not { } adetS) { Atla("adet okunamadı"); continue; }
                if (adetS < 0) { Atla("iade satırı (adet eksi)"); continue; }
                if (adetS == 0 || adetS != Math.Floor(adetS) || adetS > 10_000_000) { Atla($"adet tam sayı değil ({adetS:0.##})"); continue; }
                var fiyat = SayiOku(H("Fiyat")) ?? (SayiOku(H("Tutar")) is { } tutar ? Math.Round(tutar / adetS, 4) : (decimal?)null) ?? urun?.SatisFiyati;
                if (fiyat is null) { Atla("fiyat yok ve ürün kayıtlı değil"); continue; }
                if (fiyat is <= 0 or > 100_000_000) { Atla("fiyat 0 veya geçersiz"); continue; }
                satislar.Add(new(kod, ad, tarih, (int)adetS, fiyat));
            }
            else
            {
                if (!gorulen.Add(anahtar)) { Atla("aynı ürün dosyada tekrar ediyor"); continue; }
                int? Tam(string alan, int enAz, out bool hata)
                {
                    var x = SayiOku(H(alan)); hata = H(alan) is not null && (x is null || x != Math.Floor(x.Value) || x < enAz || x > 10_000_000);
                    return hata ? null : (int?)x;
                }
                decimal? Para(string alan, out bool hata) { var x = SayiOku(H(alan)); hata = H(alan) is not null && x is null or < 0 or > 100_000_000; return hata || x == 0 ? null : x; }
                var stokS = Tam("Stok", 0, out var h1); var koli = Tam("Koli", 1, out var h2); var min = Tam("Min", 0, out var h3); var gun = Tam("Gun", 1, out var h4);
                var sf = Para("Satis", out var h5); var af = Para("Alis", out var h6);
                if (h1) { Atla("stok 0 veya daha büyük tam sayı olmalı"); continue; }
                if (h2 || h3 || h4 || h5 || h6 || gun > 365) { Atla("fiyat, koli, minimum veya tedarik süresi geçersiz"); continue; }
                if (urun is null && sf is null) { Atla("yeni ürün için satış fiyatı gerekli"); continue; }
                var ted = es.ContainsKey("Tedarikci") ? Yazi(H("Tedarikci")) : null;
                urunler.Add(new(kod, ad, stokS, sf, af, ted is { Length: > 100 } ? ted[..100] : ted, koli, min, gun));
            }
            if (urun is null) yeni.Add(anahtar);
        }
        DateOnly? bas = satislar.Count > 0 ? satislar.Min(s => s.Tarih) : null, son = satislar.Count > 0 ? satislar.Max(s => s.Tarih) : null;
        var cakisan = bas is null ? 0 : await db.Satislar.CountAsync(s => s.Urun!.KullaniciId == isletme && s.Tarih >= bas && s.Tarih <= son);
        return (new(satislar, urunler, atlanan, atlananSayi, yeni.Count, cakisan, bas, son), null);
    }

    // ---------- Kayıt ----------
    public async Task Kaydet(string isletme, Tablo t, bool satis, Dictionary<string, int> es, Hazirlik h, bool aralikDegistir)
    {
        await using var db = await fabrika.CreateDbContextAsync();
        await using var islem = await db.Database.BeginTransactionAsync();
        var bul = new UrunBulucu(await db.Urunler.Where(u => u.KullaniciId == isletme).ToListAsync());

        if (satis && aralikDegistir && h.Bas is not null)
            await db.Satislar.Where(s => s.Urun!.KullaniciId == isletme && s.Tarih >= h.Bas && s.Tarih <= h.Son).ExecuteDeleteAsync();

        Urun Getir(string kod, string ad, decimal fiyat)
        {
            if (bul.Bul(kod, ad) is { } var_) return var_;
            var u = new Urun { KullaniciId = isletme, Kod = kod != "" ? kod : bul.KodUret(ad), Ad = ad != "" ? ad : kod, SatisFiyati = fiyat };
            db.Urunler.Add(u); bul.Ekle(u);
            return u;
        }
        // Yeni ürünün satış fiyatı, dosyadaki en son satışın fiyatı olsun
        foreach (var s in h.Satislar.OrderByDescending(s => s.Tarih))
            db.Satislar.Add(new Satis { Urun = Getir(s.Kod, s.Ad, s.Fiyat!.Value), Tarih = s.Tarih, Adet = s.Adet, BirimFiyat = s.Fiyat.Value });
        foreach (var x in h.Urunler)
        {
            var u = Getir(x.Kod, x.Ad, x.Satis ?? 0);
            if (x.Ad != "") u.Ad = x.Ad;
            if (x.Stok is { } st) StokServisi.StokDegistir(u, st, HareketTuru.ExcelYukleme, stok.Yapan);
            if (x.Satis is { } sf) u.SatisFiyati = sf;
            if (x.Alis is { } af) u.AlisFiyati = af;
            if (!string.IsNullOrEmpty(x.Tedarikci)) u.Tedarikci = x.Tedarikci;
            if (x.Koli is { } k) u.KoliAdedi = k;
            if (x.Min is { } m) u.MinSiparis = m;
            if (x.Gun is { } g) u.TedarikGun = g;
        }

        var (imza, tur, json) = (Imza(t), TurAdi(satis), JsonSerializer.Serialize(es));
        var e = await db.Eslesmeler.SingleOrDefaultAsync(q => q.KullaniciId == isletme && q.Tur == tur && q.Imza == imza);
        if (e is null) db.Eslesmeler.Add(new ExcelEslesmesi { KullaniciId = isletme, Tur = tur, Imza = imza, Json = json });
        else e.Json = json;
        await db.SaveChangesAsync();
        await islem.CommitAsync();
    }

    /// <summary>Ürünü önce koduna, kod yoksa adına göre bulur.</summary>
    private sealed class UrunBulucu
    {
        private readonly Dictionary<string, Urun> kodla = [], adla = [];
        public UrunBulucu(IEnumerable<Urun> u) { foreach (var x in u) Ekle(x); }
        public static string AdAnahtari(string ad) => "ad:" + ad.Trim().ToLower(Tr);
        public void Ekle(Urun u) { kodla[u.Kod] = u; adla.TryAdd(AdAnahtari(u.Ad), u); }
        public Urun? Bul(string kod, string ad) => kod != "" ? kodla.GetValueOrDefault(kod) : adla.GetValueOrDefault(AdAnahtari(ad));
        public string KodUret(string ad)
        {
            var kok = new string(ad.ToUpper(Tr).Where(char.IsLetterOrDigit).Take(8).ToArray());
            for (var i = 1; ; i++) { var k = $"{kok}-{i}"; if (!kodla.ContainsKey(k)) return k; }
        }
    }

    // ---------- Hücre çevirme ----------
    private static string Yazi(object? x) => x switch
    {
        null => "", double d => d.ToString("0.############", CultureInfo.InvariantCulture), DateTime t => t.ToString("dd.MM.yyyy"), _ => x.ToString()!.Trim()
    };

    public static DateOnly? TarihOku(object? x)
    {
        if (x is DateTime d) return DateOnly.FromDateTime(d);
        if (x is double n) return n is > 36526 and < 73051 ? DateOnly.FromDateTime(DateTime.FromOADate(n)) : null;   // 2000-2099 arası Excel günü
        if (x is not string s) return null;
        var ilk = s.Trim().Split(' ', 'T')[0];
        string[] bicimler = ["d.M.yyyy", "d/M/yyyy", "d-M-yyyy", "yyyy-M-d", "yyyy/M/d", "yyyy.M.d", "d.M.yy", "d/M/yy", "yyyyMMdd"];
        return DateOnly.TryParseExact(ilk, bicimler, CultureInfo.InvariantCulture, DateTimeStyles.None, out var t) ? t : null;
    }

    /// <summary>1.234,56 ve 1,234.56 ve ₺1.250 yazımlarını okur. Tek noktadan sonra tam 3 hane varsa binlik ayracı sayılır.</summary>
    public static decimal? SayiOku(object? x)
    {
        if (x is double d) return Math.Abs(d) < 1e15 ? (decimal)d : null;
        if (x is not string s) return null;
        s = s.Replace("₺", "").Replace("TL", "", StringComparison.OrdinalIgnoreCase).Replace("adet", "", StringComparison.OrdinalIgnoreCase).Replace("\u00A0", "").Replace(" ", "");
        int v = s.LastIndexOf(','), n = s.LastIndexOf('.');
        if (v >= 0 && n >= 0) s = v > n ? s.Replace(".", "").Replace(',', '.') : s.Replace(",", "");
        else if (v >= 0) s = s.Count(c => c == ',') > 1 ? s.Replace(",", "") : s.Replace(',', '.');
        else if (n >= 0 && (s.Count(c => c == '.') > 1 || s.Length - n - 1 == 3)) s = s.Replace(".", "");
        return decimal.TryParse(s, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var y) ? y : null;
    }
}
