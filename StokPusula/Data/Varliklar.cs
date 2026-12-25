using System.ComponentModel.DataAnnotations;
using StokPusula.Cekirdek;

namespace StokPusula.Data;

public class Urun
{
    public int Id { get; set; }
    public string KullaniciId { get; set; } = "";

    [Required(ErrorMessage = "Ürün kodu yazın."), MaxLength(40, ErrorMessage = "Kod en fazla 40 karakter olabilir.")]
    public string Kod { get; set; } = "";

    [Required(ErrorMessage = "Ürün adı yazın."), MaxLength(150, ErrorMessage = "Ad en fazla 150 karakter olabilir.")]
    public string Ad { get; set; } = "";

    [Range(0, 10_000_000, ErrorMessage = "Stok 0 veya daha büyük olmalı.")]
    public int MevcutStok { get; set; }

    /// <summary>Sipariş verilmiş ama henüz gelmemiş miktar.</summary>
    [Range(0, 10_000_000, ErrorMessage = "Yoldaki miktar 0 veya daha büyük olmalı.")]
    public int YoldakiStok { get; set; }

    [Range(1, 365, ErrorMessage = "Tedarik süresi 1 ile 365 gün arasında olmalı.")]
    public int TedarikGun { get; set; } = 14;

    [Range(0.01, 100_000_000, ErrorMessage = "Satış fiyatı 0'dan büyük olmalı.")]
    public decimal SatisFiyati { get; set; }

    /// <summary>Boşsa parasal hesaplarda satış fiyatı kullanılır.</summary>
    [Range(0.01, 100_000_000, ErrorMessage = "Alış fiyatı 0'dan büyük olmalı.")]
    public decimal? AlisFiyati { get; set; }

    [MaxLength(100, ErrorMessage = "Tedarikçi adı en fazla 100 karakter olabilir.")]
    public string Tedarikci { get; set; } = "";

    [Range(1, 1_000_000, ErrorMessage = "Koli adedi en az 1 olmalı.")]
    public int KoliAdedi { get; set; } = 1;

    [Range(0, 1_000_000, ErrorMessage = "Minimum sipariş 0 veya daha büyük olmalı.")]
    public int MinSiparis { get; set; }

    public MevsimAyari Mevsim { get; set; }

    public DateOnly? SonSayim { get; set; }

    public List<Satis> Satislar { get; set; } = [];
    public List<StokHareketi> Hareketler { get; set; } = [];
}

public class Satis
{
    public int Id { get; set; }
    public int UrunId { get; set; }
    public Urun? Urun { get; set; }
    public DateOnly Tarih { get; set; }
    public int Adet { get; set; }
    public decimal BirimFiyat { get; set; }
    /// <summary>Satışı giren kişi. Dosyadan gelen satışta boştur.</summary>
    [MaxLength(100)] public string Kim { get; set; } = "";
}

public enum HareketTuru { Acilis, Satis, MalKabul, ExcelYukleme, ManuelDuzeltme, Sayim }

/// <summary>Eldeki stoğun her değişimi. Kayıtlar arayüzden değiştirilemez.</summary>
public class StokHareketi
{
    public int Id { get; set; }
    public int UrunId { get; set; }
    public Urun? Urun { get; set; }
    public DateTime Zaman { get; set; }
    public HareketTuru Tur { get; set; }
    public int Onceki { get; set; }
    public int Yeni { get; set; }
    [MaxLength(100)] public string Kim { get; set; } = "";
    public int Degisim => Yeni - Onceki;
}

public enum KasaTuru { AcilisBakiyesi, Satis, TedarikciOdemesi, Gider, Gelir, MalKabul, AcilisBorcu, BorcDuzeltme }

/// <summary>
/// Kasa ve tedarikçi borcu aynı defterde tutulur. KasaTutar eldeki parayı, BorcTutar tedarikçiye borcu değiştirir.
/// Tedarikçiye ödeme ikisini birden azaltır.
/// </summary>
public class KasaHareketi
{
    public int Id { get; set; }
    public string KullaniciId { get; set; } = "";
    public DateTime Zaman { get; set; }
    public KasaTuru Tur { get; set; }
    public decimal KasaTutar { get; set; }
    public decimal BorcTutar { get; set; }
    [MaxLength(100)] public string Tedarikci { get; set; } = "";
    [MaxLength(200)] public string Aciklama { get; set; } = "";
    [MaxLength(100)] public string Kim { get; set; } = "";
    public int? SatisId { get; set; }
    public Satis? Satis { get; set; }
}

/// <summary>Kullanıcının dosyasındaki sütunların neye karşılık geldiği. Aynı başlıklı dosya gelince hatırlanır.</summary>
public class ExcelEslesmesi
{
    public int Id { get; set; }
    public string KullaniciId { get; set; } = "";
    [MaxLength(20)] public string Tur { get; set; } = "";
    [MaxLength(64)] public string Imza { get; set; } = "";
    public string Json { get; set; } = "";
}
