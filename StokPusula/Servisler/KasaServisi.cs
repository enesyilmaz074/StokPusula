using Microsoft.EntityFrameworkCore;
using StokPusula.Data;

namespace StokPusula.Servisler;

public record KasaOzeti(decimal Kasa, List<(string Tedarikci, decimal Borc)> Borclar, bool AcilisVar)
{
    public decimal ToplamBorc => Borclar.Sum(b => b.Borc);
}

public class KasaServisi(IDbContextFactory<ApplicationDbContext> fabrika, StokServisi stok)
{
    public async Task<KasaOzeti> OzetGetir(string isletme)
    {
        await using var db = await fabrika.CreateDbContextAsync();
        var hepsi = await db.Kasa.AsNoTracking().Where(k => k.KullaniciId == isletme)
            .Select(k => new { k.Tur, k.Tedarikci, k.KasaTutar, k.BorcTutar }).ToListAsync();
        return new(hepsi.Sum(k => k.KasaTutar),
            hepsi.GroupBy(k => k.Tedarikci).Select(g => (g.Key, g.Sum(x => x.BorcTutar))).Where(x => x.Item2 != 0)
                 .OrderByDescending(x => x.Item2).ToList(),
            hepsi.Any(k => k.Tur == KasaTuru.AcilisBakiyesi));
    }

    public async Task<List<KasaHareketi>> Getir(string isletme, int adet)
    {
        await using var db = await fabrika.CreateDbContextAsync();
        return await db.Kasa.AsNoTracking().Where(k => k.KullaniciId == isletme)
            .OrderByDescending(k => k.Zaman).ThenByDescending(k => k.Id).Take(adet).ToListAsync();
    }

    public async Task<string?> Ekle(string isletme, KasaTuru tur, decimal tutar, string tedarikci, string aciklama)
    {
        if (tutar is <= 0 or > 10_000_000_000) return "Tutar 0'dan büyük olmalı.";
        tedarikci = tedarikci.Trim(); aciklama = aciklama.Trim();
        if (tur is KasaTuru.TedarikciOdemesi or KasaTuru.AcilisBorcu or KasaTuru.BorcDuzeltme && tedarikci == "") return "Tedarikçi yaz.";
        if (tedarikci.Length > 100 || aciklama.Length > 200) return "Tedarikçi en fazla 100, açıklama en fazla 200 karakter olabilir.";
        (decimal kasa, decimal borc) = tur switch
        {
            KasaTuru.AcilisBakiyesi or KasaTuru.Gelir => (tutar, 0m),
            KasaTuru.Gider => (-tutar, 0m),
            KasaTuru.TedarikciOdemesi => (-tutar, -tutar),
            KasaTuru.AcilisBorcu => (0m, tutar),
            KasaTuru.BorcDuzeltme => (0m, -tutar),
            _ => throw new ArgumentOutOfRangeException(nameof(tur))
        };
        await using var db = await fabrika.CreateDbContextAsync();
        db.Kasa.Add(new KasaHareketi { KullaniciId = isletme, Zaman = DateTime.Now, Tur = tur, KasaTutar = kasa, BorcTutar = borc,
            Tedarikci = borc == 0 ? "" : tedarikci, Aciklama = aciklama, Kim = stok.Yapan });
        await db.SaveChangesAsync();
        return null;
    }

    /// <summary>Satış ve mal kabul kayıtları buradan silinemez, kaynağından düzeltilir.</summary>
    public async Task Sil(string isletme, int id)
    {
        await using var db = await fabrika.CreateDbContextAsync();
        await db.Kasa.Where(k => k.Id == id && k.KullaniciId == isletme && k.Tur != KasaTuru.Satis).ExecuteDeleteAsync();
    }
}
