using StokPusula.Cekirdek;
using StokPusula.Data;

namespace StokPusula.Components.Ortak;

public static class Bicim
{
    public static string Tl(decimal x) => "₺" + x.ToString("N0");
    public static string Gun(double? g) => g is null ? "satış yok" : g < 1 ? (g == 0 ? "bitti" : "1 günden az") : $"{Math.Floor(g.Value):N0} gün";
    public static string Ad(HareketTuru t) => t switch
    {
        HareketTuru.Acilis => "Açılış stoğu", HareketTuru.Satis => "Satış", HareketTuru.MalKabul => "Mal kabul",
        HareketTuru.ExcelYukleme => "Excel yükleme", HareketTuru.ManuelDuzeltme => "Elle düzeltme", _ => "Sayım"
    };
    public static string Ad(KasaTuru t) => t switch
    {
        KasaTuru.AcilisBakiyesi => "Açılış bakiyesi", KasaTuru.Satis => "Satış", KasaTuru.TedarikciOdemesi => "Tedarikçiye ödeme",
        KasaTuru.Gider => "Gider", KasaTuru.Gelir => "Diğer gelir", KasaTuru.MalKabul => "Mal kabul",
        KasaTuru.AcilisBorcu => "Önceden kalan borç", _ => "Borç düzeltme"
    };
    public static string TlFark(decimal d) => d == 0 ? "" : (d > 0 ? "+" : "−") + Tl(Math.Abs(d));
    public static string SiparisMetni(IEnumerable<(Urun Urun, int Adet)> satirlar) => "Merhaba, şu ürünleri rica ediyorum:\n"
        + string.Join("\n", satirlar.Select(x => $"- {x.Urun.Ad} ({x.Adet:N0} adet{(x.Urun.KoliAdedi > 1 ? $", {x.Adet / x.Urun.KoliAdedi:N0} koli" : "")})"))
        + "\nTeşekkürler.";
    public static string Fark(int d) => d > 0 ? $"+{d:N0}" : d < 0 ? $"−{-d:N0}" : "0";
}
