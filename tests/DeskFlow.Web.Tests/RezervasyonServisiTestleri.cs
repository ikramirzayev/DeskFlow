using Xunit;
using DeskFlow.Web.Models;
using DeskFlow.Web.Services;
using static DeskFlow.Web.Tests.TestVeritabani;

namespace DeskFlow.Web.Tests;

public class RezervasyonServisiTestleri
{
    [Fact]
    public async Task Gecerli_rezervasyon_olusturulur_ve_UTC_saklanir()
    {
        using var db = Olustur();
        var (_, a1, _) = await SalonVeMasalarEkleAsync(db);
        var servis = new RezervasyonServisi(db);

        var sonuc = await servis.OlusturAsync(Ogrenci1, a1.Id, Yarin(10), Yarin(12));

        Assert.True(sonuc.Basarili, sonuc.Hata);
        Assert.Equal(RezervasyonDurumu.Beklemede, sonuc.Rezervasyon!.Durum);
        Assert.Equal(RezervasyonServisi.YereldenUtc(Yarin(10)), sonuc.Rezervasyon.Baslangic);
        Assert.Single(db.Rezervasyonlar);
    }

    [Fact]
    public async Task Ayni_masaya_cakisan_saat_reddedilir()
    {
        using var db = Olustur();
        var (_, a1, _) = await SalonVeMasalarEkleAsync(db);
        var servis = new RezervasyonServisi(db);
        await servis.OlusturAsync(Ogrenci1, a1.Id, Yarin(10), Yarin(12));

        // 11:00–13:00, 10:00–12:00 ile bir saat üst üste biniyor.
        var sonuc = await servis.OlusturAsync(Ogrenci2, a1.Id, Yarin(11), Yarin(13));

        Assert.False(sonuc.Basarili);
        Assert.True(sonuc.Cakisma);
    }

    [Fact]
    public async Task Biri_bitince_digeri_baslayabilir()
    {
        using var db = Olustur();
        var (_, a1, _) = await SalonVeMasalarEkleAsync(db);
        var servis = new RezervasyonServisi(db);
        await servis.OlusturAsync(Ogrenci1, a1.Id, Yarin(10), Yarin(12));

        // Uç durum: 12:00'de biten ile 12:00'de başlayan çakışmaz (koşul < ile yazıldı, <= değil).
        var sonuc = await servis.OlusturAsync(Ogrenci2, a1.Id, Yarin(12), Yarin(14));

        Assert.True(sonuc.Basarili, sonuc.Hata);
    }

    [Fact]
    public async Task Ayni_kullanici_ayni_saatte_iki_masa_alamaz()
    {
        using var db = Olustur();
        var (_, a1, a2) = await SalonVeMasalarEkleAsync(db);
        var servis = new RezervasyonServisi(db);
        await servis.OlusturAsync(Ogrenci1, a1.Id, Yarin(10), Yarin(12));

        var sonuc = await servis.OlusturAsync(Ogrenci1, a2.Id, Yarin(11), Yarin(12));

        Assert.False(sonuc.Basarili);
        Assert.True(sonuc.Cakisma);
    }

    [Theory]
    [InlineData(20)]   // 30 dakikadan kısa
    [InlineData(300)]  // 4 saatten uzun
    public async Task Sure_siniri_disindaki_rezervasyon_reddedilir(int dakika)
    {
        using var db = Olustur();
        var (_, a1, _) = await SalonVeMasalarEkleAsync(db);
        var servis = new RezervasyonServisi(db);

        var sonuc = await servis.OlusturAsync(Ogrenci1, a1.Id, Yarin(10), Yarin(10).AddMinutes(dakika));

        Assert.False(sonuc.Basarili);
        Assert.False(sonuc.Cakisma);
    }

    [Fact]
    public async Task Yedi_gunden_ileri_tarih_reddedilir()
    {
        using var db = Olustur();
        var (_, a1, _) = await SalonVeMasalarEkleAsync(db);
        var servis = new RezervasyonServisi(db);
        var sekizGunSonra = DateTime.Today.AddDays(8).AddHours(10);

        var sonuc = await servis.OlusturAsync(Ogrenci1, a1.Id, sekizGunSonra, sekizGunSonra.AddHours(1));

        Assert.False(sonuc.Basarili);
        Assert.Contains("7 gün", sonuc.Hata);
    }

    [Fact]
    public async Task Gecmis_zamana_rezervasyon_yapilamaz()
    {
        using var db = Olustur();
        var (_, a1, _) = await SalonVeMasalarEkleAsync(db);
        var servis = new RezervasyonServisi(db);
        var dun = DateTime.Today.AddDays(-1).AddHours(10);

        var sonuc = await servis.OlusturAsync(Ogrenci1, a1.Id, dun, dun.AddHours(1));

        Assert.False(sonuc.Basarili);
        Assert.Contains("Geçmiş", sonuc.Hata);
    }

    [Fact]
    public async Task Salon_kapanis_saatini_asan_rezervasyon_reddedilir()
    {
        using var db = Olustur();
        var (_, a1, _) = await SalonVeMasalarEkleAsync(db);
        var servis = new RezervasyonServisi(db);

        // Salon 22:00'de kapanıyor.
        var sonuc = await servis.OlusturAsync(Ogrenci1, a1.Id, Yarin(21), Yarin(23));

        Assert.False(sonuc.Basarili);
        Assert.Contains("saatleri arasında", sonuc.Hata);
    }

    [Fact]
    public async Task Kendi_gelecekteki_rezervasyonunu_iptal_edebilir()
    {
        using var db = Olustur();
        var (_, a1, _) = await SalonVeMasalarEkleAsync(db);
        var servis = new RezervasyonServisi(db);
        var rez = (await servis.OlusturAsync(Ogrenci1, a1.Id, Yarin(10), Yarin(12))).Rezervasyon!;

        var sonuc = await servis.IptalEtAsync(rez.Id, Ogrenci1);

        Assert.Equal(IptalSonucu.Tamam, sonuc);
        Assert.Equal(RezervasyonDurumu.Iptal, rez.Durum);
        // Kayıt silinmedi, geçmişte görünmeye devam eder.
        Assert.Single(db.Rezervasyonlar);
    }

    [Fact]
    public async Task Baskasinin_rezervasyonu_iptal_edilemez()
    {
        using var db = Olustur();
        var (_, a1, _) = await SalonVeMasalarEkleAsync(db);
        var servis = new RezervasyonServisi(db);
        var rez = (await servis.OlusturAsync(Ogrenci1, a1.Id, Yarin(10), Yarin(12))).Rezervasyon!;

        var sonuc = await servis.IptalEtAsync(rez.Id, Ogrenci2);

        Assert.Equal(IptalSonucu.YetkiYok, sonuc);
        Assert.Equal(RezervasyonDurumu.Beklemede, rez.Durum);
    }

    [Fact]
    public async Task Baslamis_rezervasyon_iptal_edilemez_olmayan_bulunamaz()
    {
        using var db = Olustur();
        var (_, a1, _) = await SalonVeMasalarEkleAsync(db);
        var servis = new RezervasyonServisi(db);
        // 30 dakika önce başlamış: kuralları atlamak için doğrudan veritabanına ekliyoruz.
        var baslamis = new Rezervasyon
        {
            KullaniciId = Ogrenci1,
            MasaId = a1.Id,
            Baslangic = DateTime.UtcNow.AddMinutes(-30),
            Bitis = DateTime.UtcNow.AddMinutes(30),
            Durum = RezervasyonDurumu.Aktif
        };
        db.Rezervasyonlar.Add(baslamis);
        await db.SaveChangesAsync();

        Assert.Equal(IptalSonucu.IptalEdilemez, await servis.IptalEtAsync(baslamis.Id, Ogrenci1));
        Assert.Equal(IptalSonucu.Bulunamadi, await servis.IptalEtAsync(999, Ogrenci1));
    }

    [Fact]
    public async Task Iptal_edilen_saat_yeniden_rezerve_edilebilir()
    {
        using var db = Olustur();
        var (_, a1, _) = await SalonVeMasalarEkleAsync(db);
        var servis = new RezervasyonServisi(db);
        var ilk = (await servis.OlusturAsync(Ogrenci1, a1.Id, Yarin(10), Yarin(12))).Rezervasyon!;
        await servis.IptalEtAsync(ilk.Id, Ogrenci1);

        // Çakışma sorgusu sadece Beklemede ve Aktif durumlara bakıyor.
        var sonuc = await servis.OlusturAsync(Ogrenci2, a1.Id, Yarin(10), Yarin(12));

        Assert.True(sonuc.Basarili, sonuc.Hata);
    }

    [Fact]
    public async Task Bos_masa_aramasi_dolu_masayi_getirmez()
    {
        using var db = Olustur();
        var (_, a1, a2) = await SalonVeMasalarEkleAsync(db);
        var servis = new RezervasyonServisi(db);
        await servis.OlusturAsync(Ogrenci1, a1.Id, Yarin(10), Yarin(12));
        var yarin = DateOnly.FromDateTime(Yarin(0));

        var (hata, masalar) = await servis.BosMasalarAsync(
            yarin, new TimeOnly(11, 0), new TimeOnly(13, 0), null, false, false);

        Assert.Null(hata);
        Assert.DoesNotContain(masalar, m => m.Id == a1.Id);
        Assert.Contains(masalar, m => m.Id == a2.Id);
    }

    [Fact]
    public async Task Bos_masa_aramasi_filtreleri_uygular()
    {
        using var db = Olustur();
        var (_, a1, a2) = await SalonVeMasalarEkleAsync(db);
        var servis = new RezervasyonServisi(db);
        var yarin = DateOnly.FromDateTime(Yarin(0));

        var (_, prizliler) = await servis.BosMasalarAsync(
            yarin, new TimeOnly(10, 0), new TimeOnly(12, 0), null, sadecePrizli: true, sadeceSessiz: false);
        var (_, sessizler) = await servis.BosMasalarAsync(
            yarin, new TimeOnly(10, 0), new TimeOnly(12, 0), null, sadecePrizli: false, sadeceSessiz: true);

        Assert.Equal(new[] { a1.Id }, prizliler.Select(m => m.Id));
        Assert.Equal(new[] { a2.Id }, sessizler.Select(m => m.Id));
    }

    [Fact]
    public async Task Bos_masa_aramasinda_kural_disi_saat_hata_doner()
    {
        using var db = Olustur();
        await SalonVeMasalarEkleAsync(db);
        var servis = new RezervasyonServisi(db);
        var yarin = DateOnly.FromDateTime(Yarin(0));

        // 5 saat: en fazla 4 saat kuralına takılır.
        var (hata, masalar) = await servis.BosMasalarAsync(
            yarin, new TimeOnly(9, 0), new TimeOnly(14, 0), null, false, false);

        Assert.NotNull(hata);
        Assert.Empty(masalar);
    }
}
