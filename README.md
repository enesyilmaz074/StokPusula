# StokPusula

Küçük işletmelere **hangi üründen, ne zaman, ne kadar sipariş vereceğini** söyleyen web uygulaması.

![Panel](ekran/panel.png)

**Teknolojiler:** C#, .NET 10, Blazor, Entity Framework Core, SQLite, ASP.NET Core Identity, ClosedXML, xUnit

Problem tanımı, kurallar ve özellik kararları bana ait. Kod, yapay zekâ (Claude) desteğiyle geliştirildi.

| Bütçe planı | Ürün grafiği | Telefon |
|---|---|---|
| ![Bütçe planı](ekran/butce-plani.png) | ![Ürün grafiği](ekran/urun-grafigi.png) | ![Telefon](ekran/telefon.png) |

Ekran görüntülerindeki veri kurgusaldır.

## Ne yapar?

- Her işletme kendi hesabını açar, yalnızca kendi verisini görür
- Ürün ve satış girişi elle ya da Excel ile yapılır. Hatalı dosyada hiçbir şey kaydedilmez, hatalar satır satır gösterilir
- Son 12 tam ayın satışına göre ABC-XYZ sınıfı, emniyet stoğu ve yeniden sipariş noktası hesaplanır
- Stoğu sipariş noktasına inen ürünler miktarıyla listelenir ve Excel olarak indirilir
- Sipariş listesi tedarikçiye göre gruplanır, minimum siparişe ve tam koliye yuvarlanır, WhatsApp metni olarak kopyalanır
- Kalan stok gün olarak gösterilir, mal gelene kadar yetmeyecek ürünler kırmızıyla işaretlenir
- Ölü stok (90 gündür satışsız) ve fazla stok (6 aydan uzun yetecek) bağladığı nakitle listelenir
- Hizmet düzeyi ve sipariş süresi değişikliğinin parasal etkisi kaydetmeden önce görülür
- Son 30 günün satış hızı önceki 6 ayla kıyaslanır: Hızlanıyor / Yavaşlıyor
- Döngüsel sayım: A ayda bir, B 3 ayda bir, C yılda bir
- Her stok değişimi nedeniyle birlikte kayda geçer
- **Mevsimsellik:** sezonluk ürünler kendiliğinden bulunur, sipariş önümüzdeki günlerin talebine göre hesaplanır
- **Bütçe planı:** sınırlı parayı, stok bittiği için kaybedilecek kârı en aza indirecek şekilde ürünlere dağıtır
- **Zam öncesi alım:** zam oranı ile paranın maliyetini karşılaştırıp kârlı fazla alım miktarını bulur
- **Tahmin isabeti:** geçmiş aylar geriye dönük tahmin edilir, sapma basit yöntemle karşılaştırılarak gösterilir
- **Dosyamı tanı:** başka programlardan alınan Excel ve CSV dosyaları sütun eşleştirmesiyle okunur, düzen hatırlanır
- **Kasa ve borç:** kasadaki para ve tedarikçi borçları, satış ve mal kabulle kendiliğinden güncellenir
- **Patron ve kasiyer hesapları:** kasiyer yalnızca satış girebilir
- Web uygulaması ya da .NET kurulumu gerektirmeyen Windows programı olarak çalışır
- Yoldaki sipariş hesaba katılır, aynı ürün iki kez sipariş edilmez

## Hesaplama

| Kavram | Kural |
|---|---|
| ABC | Kümülatif ciro: A ilk %80, B sonraki %15, C kalan. Sınırı aşan ürün üst sınıfta kalır |
| XYZ | Değişim katsayısı: X ≤ 0,5, Y ≤ 1,0, Z > 1,0 |
| Emniyet stoğu | Z × aylık standart sapma × √(tedarik süresi / ay uzunluğu) |
| Sipariş noktası | Tedarik süresindeki ortalama talep + emniyet stoğu |
| Sipariş miktarı | Sipariş noktası − (eldeki + yoldaki) + kapsama süresinin talebi (varsayılan 30 gün), minimuma ve tam koliye yuvarlanır |
| Mevsim | En az 12 ay veri varken, satışın %55'inden fazlası art arda 4 aydaysa ve iki komşu ay ortalamanın %30 üstündeyse. 24 ay varsa iki yılın korelasyonu en az 0,5 olmalı |
| Bütçe planı | Çoktan seçmeli sırt çantası problemi, dinamik programlama. Miktarın değeri gazeteci çocuk modeliyle (beklenen önlenen kâr kaybı). 300 rastgele problemde kaba kuvvet çözümüyle karşılaştırıldı |
| Zam öncesi alım | Başa baş gün = 365 × zam / yıllık para maliyeti |
| Tahmin sapması | WAPE: toplam mutlak hata / toplam gerçek satış |
| Yetme süresi | Eldeki stok / ortalama günlük satış |
| Trend | Son 30 gün, önceki en çok 180 güne göre ±%25. Az satışta hesaplanmaz |
| Sipariş stoğu | Kapsama süresi talebinin yarısı (ortalama döngü stoğu) |

## Yapı

- `StokPusula.Cekirdek`: hesaplama motoru, arayüz ve veritabanından bağımsız
- `StokPusula`: web uygulaması, hesap sistemi, veritabanı
- `StokPusula.Testler`: hesaplama testleri
- `android`: aynı ağdaki programa bağlanan Android uygulaması
- `Ornek_Market.xlsx`: denemek için kurgusal market verisi (140 ürün, 28.760 satış). Hesap açıp **Şablonla yükle** sayfasından yüklenir

## Çalıştırma

.NET 10 SDK gerekir. Windows'ta `BASLAT.bat` dosyasına çift tıklayın ya da:

```
cd StokPusula
dotnet run --launch-profile http
```

Aynı ağdaki telefonlardan kullanmak için `BASLAT_TELEFON.bat` dosyasını açın ve pencerede yazan adrese telefondan girin.

Testler: `dotnet test`

Windows programı üretmek için:

```
dotnet publish StokPusula -c Release -r win-x64 -p:Masaustu=true -o cikti
```

Veri `%LOCALAPPDATA%\StokPusula` klasöründe durur, günde bir yedek alınır (son 14 gün).

## Sınırlamalar

- Talebin yaklaşık normal dağıldığı ve tedarik süresinin sabit olduğu varsayılır
- Tek yıllık veride mevsim ile tesadüf kesin ayrılamaz. Kullanıcı ürünü elle sezonluk ya da değil diye işaretleyebilir
- Trend etiketi yalnızca uyarır, miktarı değiştirmez
- Bütçe planı ürünlerin talebini birbirinden bağımsız sayar
- Şifre sıfırlama ve e-posta doğrulama henüz yoktur

---
Muhammet Enes Yılmaz, Endüstri Mühendisi
