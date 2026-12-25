namespace StokPusula.Cekirdek;

public enum MevsimAyari { Otomatik, Sezonluk, SezonlukDegil }

/// <summary>
/// Bir ürünün gelecek talebi. Sezonluk değilse her ay ortalama talep beklenir.
/// Sezonluksa her takvim ayının kendi beklentisi vardır.
/// </summary>
public class TalepTahmini
{
    private readonly double[] ayTalebi = new double[12];   // 0 = Ocak
    private readonly double sapma;                         // sezonluk değilse aylık std. sapma
    private readonly double belirsizlik;                   // sezonluksa göreli hata

    public bool Sezonluk { get; }
    public double AylikOrtalama { get; }

    /// <param name="gecmis">Eskiden yeniye TAM aylar (en çok son 24 ayı kullanılır).</param>
    /// <param name="sonrakiAy">Geçmişin bittiği aydan sonraki ayın ilk günü.</param>
    public TalepTahmini(IReadOnlyList<int> gecmis, DateOnly sonrakiAy, MevsimAyari ayar = MevsimAyari.Otomatik)
    {
        var son24 = gecmis.Skip(Math.Max(0, gecmis.Count - 24)).ToArray();
        var son12 = son24.Skip(Math.Max(0, son24.Length - 12)).ToArray();
        AylikOrtalama = son12.Length == 0 ? 0 : son12.Average();
        sapma = son12.Length < 2 ? 0 : Math.Sqrt(son12.Sum(a => Math.Pow(a - AylikOrtalama, 2)) / (son12.Length - 1));
        Array.Fill(ayTalebi, AylikOrtalama);
        if (son24.Length < 12 || AylikOrtalama <= 0 || ayar == MevsimAyari.SezonlukDegil) return;

        // Takvim aylarına göre ortalama profil
        int TakvimAyi(int i) => sonrakiAy.AddMonths(i - son24.Length).Month - 1;
        var profil = Enumerable.Range(0, 12).Select(ay =>
            Enumerable.Range(0, son24.Length).Where(i => TakvimAyi(i) == ay).Average(i => (double)son24[i])).ToArray();
        if (ayar == MevsimAyari.Otomatik && !MevsimVar(profil, son24)) return;

        // Tek yılın tesadüfünü yumuşat: yarısı ayın kendisi, dörtte biri komşu aylar.
        // Seviye son 12 aya göre ayarlanır, böylece büyüyen ürün eski yıla çekilmez.
        var olcek = AylikOrtalama / profil.Average();
        for (var ay = 0; ay < 12; ay++)
            ayTalebi[ay] = olcek * (.25 * profil[(ay + 11) % 12] + .5 * profil[ay] + .25 * profil[(ay + 1) % 12]);
        var kayma = son24.Length - 12;
        var hata = son12.Select((a, i) => Math.Abs(a - ayTalebi[TakvimAyi(i + kayma)])).Sum() / son12.Sum();
        belirsizlik = Math.Max(.2, 1.25 * hata);   // ortalama mutlak hatadan std. sapmaya geçiş
        Sezonluk = true;
    }

    /// <summary>
    /// Yılın %55'inden fazlası art arda 4 ayda satılıyor ve en az iki komşu ay ortalamanın %30 üstündeyse sezonluktur.
    /// İki yıllık veri varsa iki yılın da benzer seyretmesi istenir.
    /// </summary>
    private static bool MevsimVar(double[] profil, int[] son24)
    {
        double toplam = profil.Sum(), ort = toplam / 12;
        if (son24.TakeLast(12).Sum() < 24) return false;   // çok az satışta desen tesadüf olabilir
        var enYogun = Enumerable.Range(0, 12).Max(b => Enumerable.Range(0, 4).Sum(k => profil[(b + k) % 12])) / toplam;
        var komsu = Enumerable.Range(0, 12).Any(b => profil[b] >= 1.3 * ort && profil[(b + 1) % 12] >= 1.3 * ort);
        if (enYogun < .55 || !komsu) return false;
        return son24.Length < 24 || Korelasyon(son24[..12], son24[12..]) >= .5;
    }

    private static double Korelasyon(int[] x, int[] y)
    {
        double ox = x.Average(), oy = y.Average();
        var ust = x.Zip(y, (a, b) => (a - ox) * (b - oy)).Sum();
        var alt = Math.Sqrt(x.Sum(a => (a - ox) * (a - ox)) * y.Sum(b => (b - oy) * (b - oy)));
        return alt == 0 ? 0 : ust / alt;
    }

    public double AyTalebi(int takvimAyi) => ayTalebi[takvimAyi - 1];

    /// <summary>bas gününden başlayan gun günlük dönemin beklenen talebi.</summary>
    public double Talep(DateOnly bas, int gun)
    {
        if (!Sezonluk) return AylikOrtalama * gun / StokHesaplayici.AyGun;
        double t = 0;
        for (var i = 0; i < gun; i++) t += ayTalebi[bas.AddDays(i).Month - 1] / StokHesaplayici.AyGun;
        return t;
    }

    /// <summary>Aynı dönemin talebindeki belirsizlik (standart sapma).</summary>
    public double Sapma(DateOnly bas, int gun) => Sezonluk
        ? belirsizlik * Talep(bas, gun) * Math.Sqrt(StokHesaplayici.AyGun / Math.Max(1, gun))
        : sapma * Math.Sqrt(gun / StokHesaplayici.AyGun);

    /// <summary>Stok kaç gün yeter? 3 yıldan uzunsa 3 yıl döner, talep yoksa null.</summary>
    public double? YetmeGunu(int stok, DateOnly bugun)
    {
        if (AylikOrtalama <= 0) return null;
        if (!Sezonluk) return stok / (AylikOrtalama / StokHesaplayici.AyGun);
        double kalan = stok;
        for (var g = 0; g < 1095; g++)
        {
            var gunluk = ayTalebi[bugun.AddDays(g).Month - 1] / StokHesaplayici.AyGun;
            if (kalan <= gunluk) return gunluk == 0 ? g : g + kalan / gunluk;
            kalan -= gunluk;
        }
        return 1095;
    }

    /// <summary>Mal geldiğinde (tedarik süresi sonunda) talebin yıl ortalamasına oranı.</summary>
    public double SezonOrani(DateOnly tarih) => Sezonluk ? AyTalebi(tarih.Month) / AylikOrtalama : 1;
}
