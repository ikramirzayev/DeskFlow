using Xunit;
using DeskFlow.Web.Data;
using DeskFlow.Web.Models;
using DeskFlow.Web.Services;
using static DeskFlow.Web.Tests.TestVeritabani;

namespace DeskFlow.Web.Tests;

/// Bellekteki veritabanı test bitince kendiliğinden atılır.
/// CheckInYapAsync zamanı dışarıdan aldığı için "şimdi"yi testte istediğimiz ana ayarlayabiliyoruz.
public class CheckInServisiTestleri
{
    private static readonly DateTime Baslangic = new(2026, 12, 20, 10, 0, 0, DateTimeKind.Utc);

    private static async Task<(AppDbContext Db, Rezervasyon Rez)> HazirlaAsync()
    {
        var db = Olustur();
        var (_, a1, _) = await SalonVeMasalarEkleAsync(db);
        var rez = new Rezervasyon
        {
            KullaniciId = Ogrenci1,
            MasaId = a1.Id,
            Baslangic = Baslangic,
            Bitis = Baslangic.AddHours(2),
            Durum = RezervasyonDurumu.Beklemede
        };
        db.Rezervasyonlar.Add(rez);
        await db.SaveChangesAsync();
        return (db, rez);
    }

    [Fact]
    public async Task Pencere_icinde_check_in_yapilir_ve_kayit_dusulur()
    {
        var (db, rez) = await HazirlaAsync();

        var sonuc = await new CheckInServisi(db).CheckInYapAsync(Ogrenci1, "TEST-A1", Baslangic.AddMinutes(-10));

        Assert.True(sonuc.Basarili);
        Assert.Equal(RezervasyonDurumu.Aktif, rez.Durum);
        Assert.Single(db.CheckInKayitlari);
    }

    [Fact]
    public async Task Kod_buyuk_kucuk_harf_ve_bosluktan_etkilenmez()
    {
        var (db, _) = await HazirlaAsync();

        var sonuc = await new CheckInServisi(db).CheckInYapAsync(Ogrenci1, "  test-a1 ", Baslangic);

        Assert.True(sonuc.Basarili);
    }

    [Fact]
    public async Task Erken_gelen_check_in_yapamaz()
    {
        var (db, rez) = await HazirlaAsync();

        var sonuc = await new CheckInServisi(db).CheckInYapAsync(Ogrenci1, "TEST-A1", Baslangic.AddMinutes(-20));

        Assert.Equal(CheckInDurumu.ErkenGeldi, sonuc.Durum);
        Assert.Equal(RezervasyonDurumu.Beklemede, rez.Durum);
        Assert.Empty(db.CheckInKayitlari);
    }

    [Fact]
    public async Task Gec_kalan_check_in_yapamaz()
    {
        var (db, _) = await HazirlaAsync();

        var sonuc = await new CheckInServisi(db).CheckInYapAsync(Ogrenci1, "TEST-A1", Baslangic.AddMinutes(20));

        Assert.Equal(CheckInDurumu.GecKaldi, sonuc.Durum);
    }

    [Fact]
    public async Task Yanlis_kod_ve_baskasinin_masasi()
    {
        var (db, _) = await HazirlaAsync();
        var servis = new CheckInServisi(db);

        Assert.Equal(CheckInDurumu.MasaBulunamadi, (await servis.CheckInYapAsync(Ogrenci1, "YOK-123", Baslangic)).Durum);
        // A2'de Ogrenci1'in rezervasyonu yok; A1'deki rezervasyon da Ogrenci2'nin değil.
        Assert.Equal(CheckInDurumu.RezervasyonYok, (await servis.CheckInYapAsync(Ogrenci1, "TEST-A2", Baslangic)).Durum);
        Assert.Equal(CheckInDurumu.RezervasyonYok, (await servis.CheckInYapAsync(Ogrenci2, "TEST-A1", Baslangic)).Durum);
    }

    [Fact]
    public async Task Ayni_rezervasyona_ikinci_kez_check_in_yapilamaz()
    {
        var (db, _) = await HazirlaAsync();
        var servis = new CheckInServisi(db);

        await servis.CheckInYapAsync(Ogrenci1, "TEST-A1", Baslangic);
        var ikinci = await servis.CheckInYapAsync(Ogrenci1, "TEST-A1", Baslangic.AddMinutes(1));

        // Durum artık Aktif olduğu için bekleyen rezervasyon kalmadı.
        Assert.Equal(CheckInDurumu.RezervasyonYok, ikinci.Durum);
        Assert.Single(db.CheckInKayitlari);
    }
}
