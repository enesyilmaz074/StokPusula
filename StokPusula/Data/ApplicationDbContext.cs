using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace StokPusula.Data;

public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
    : IdentityDbContext<ApplicationUser>(options)
{
    public DbSet<Urun> Urunler => Set<Urun>();
    public DbSet<Satis> Satislar => Set<Satis>();

    public DbSet<StokHareketi> Hareketler => Set<StokHareketi>();

    public DbSet<KasaHareketi> Kasa => Set<KasaHareketi>();
    public DbSet<ExcelEslesmesi> Eslesmeler => Set<ExcelEslesmesi>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);

        // Aynı kullanıcı aynı ürün kodunu iki kez kullanamaz.
        b.Entity<Urun>().HasIndex(u => new { u.KullaniciId, u.Kod }).IsUnique();
        b.Entity<Urun>().HasOne<ApplicationUser>().WithMany()
            .HasForeignKey(u => u.KullaniciId).OnDelete(DeleteBehavior.Cascade);

        b.Entity<Urun>().Property(u => u.KoliAdedi).HasDefaultValue(1);

        b.Entity<StokHareketi>().HasOne(h => h.Urun).WithMany(u => u.Hareketler)
            .HasForeignKey(h => h.UrunId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<StokHareketi>().HasIndex(h => new { h.UrunId, h.Zaman });

        b.Entity<ApplicationUser>().HasIndex(u => u.PatronId);
        b.Entity<KasaHareketi>().HasOne<ApplicationUser>().WithMany().HasForeignKey(k => k.KullaniciId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<KasaHareketi>().HasIndex(k => new { k.KullaniciId, k.Zaman });
        // Satışlar dosyadan yenilenince ya da ürün silinince kasadaki para değişmez, yalnızca bağ kopar.
        b.Entity<KasaHareketi>().HasOne(k => k.Satis).WithMany().HasForeignKey(k => k.SatisId).OnDelete(DeleteBehavior.SetNull);
        b.Entity<ExcelEslesmesi>().HasOne<ApplicationUser>().WithMany().HasForeignKey(e => e.KullaniciId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<ExcelEslesmesi>().HasIndex(e => new { e.KullaniciId, e.Tur, e.Imza }).IsUnique();

        // Ürün silinince satışları da silinir.
        b.Entity<Satis>().HasOne(s => s.Urun).WithMany(u => u.Satislar)
            .HasForeignKey(s => s.UrunId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<Satis>().HasIndex(s => new { s.UrunId, s.Tarih });
    }
}
