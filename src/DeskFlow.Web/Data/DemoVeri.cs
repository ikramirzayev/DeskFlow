using DeskFlow.Web.Models;
using DeskFlow.Web.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace DeskFlow.Web.Data;

/// Demo / sunum için örnek öğrenci ve rezervasyon verisi.
/// Sadece Development ortamında ve Rezervasyonlar tablosu boşken çalışır; ikinci kez çalıştırsan da veri çoğalmaz.
/// Öğrencilerin şifresi kodda yoktur: user-secrets'taki "Demo:Sifre" ayarından okunur.
public static class DemoVeri
{
    private static readonly (string Ad, string Soyad, string OgrenciNo, string Email)[] Ogrenciler =
    {
        ("Ayşe", "Yılmaz", "23290101", "ayse.yilmaz@ogr.deskflow.local"),
        ("Mehmet", "Demir", "23290102", "mehmet.demir@ogr.deskflow.local"),
        ("Zeynep", "Kaya", "23290103", "zeynep.kaya@ogr.deskflow.local")
    };

    // 14:00 üç kez yazıldı: raporlarda "en yoğun saat" belli olsun.
    private static readonly int[] BaslangicSaatleri = { 9, 10, 11, 13, 14, 14, 14, 15, 16, 17 };

    private record Dolu(int MasaId, string KullaniciId, DateTime BaslangicUtc, DateTime BitisUtc);

    public static async Task YukleAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var sp = scope.ServiceProvider;

        var logger = sp.GetRequiredService<ILoggerFactory>().CreateLogger("DemoVeri");

        if (!sp.GetRequiredService<IHostEnvironment>().IsDevelopment())
        {
            return;
        }

        var db = sp.GetRequiredService<AppDbContext>();
        if (await db.Rezervasyonlar.AnyAsync())
        {
            return;
        }

        var sifre = sp.GetRequiredService<IConfiguration>()["Demo:Sifre"];
        if (string.IsNullOrWhiteSpace(sifre))
        {
            logger.LogInformation(
                "Demo verisi yüklenmedi: \"Demo:Sifre\" ayarı yok. README'deki 'Demo verisi' adımına bakın.");
            return;
        }

        var masalar = await db.Masalar
            .Include(m => m.Salon)
            .Where(m => m.AktifMi && m.Salon.AktifMi)
            .OrderBy(m => m.Id)
            .ToListAsync();
        if (masalar.Count < 3)
        {
            logger.LogWarning("Demo verisi yüklenmedi: en az 3 aktif masa gerekir. Önce salon ve masa ekleyin.");
            return;
        }

        var userManager = sp.GetRequiredService<UserManager<Kullanici>>();
        var kullanicilar = new List<Kullanici>();
        foreach (var o in Ogrenciler)
        {
            var kullanici = await userManager.FindByEmailAsync(o.Email);
            if (kullanici is null)
            {
                kullanici = new Kullanici
                {
                    UserName = o.Email,
                    Email = o.Email,
                    EmailConfirmed = true,
                    Ad = o.Ad,
                    Soyad = o.Soyad,
                    OgrenciNo = o.OgrenciNo
                };
                var sonuc = await userManager.CreateAsync(kullanici, sifre);
                if (!sonuc.Succeeded)
                {
                    logger.LogWarning("Demo öğrencisi oluşturulamadı: {Hatalar}",
                        string.Join(" ", sonuc.Errors.Select(e => e.Description)));
                    return;
                }
                await userManager.AddToRoleAsync(kullanici, Roller.Ogrenci);
            }
            kullanicilar.Add(kullanici);
        }

        var rastgele = new Random(2026); // Sabit tohum: her sıfırlamada aynı veri çıkar.
        var doluluklar = new List<Dolu>();
        var simdi = DateTime.Now;

        Rezervasyon Ekle(Masa masa, Kullanici kullanici, DateTime baslangic, DateTime bitis, RezervasyonDurumu durum)
        {
            var rezervasyon = new Rezervasyon
            {
                KullaniciId = kullanici.Id,
                MasaId = masa.Id,
                Baslangic = RezervasyonServisi.YereldenUtc(baslangic),
                Bitis = RezervasyonServisi.YereldenUtc(bitis),
                Durum = durum,
                OlusturmaTarihi = RezervasyonServisi.YereldenUtc(baslangic).AddHours(-rastgele.Next(2, 60))
            };
            db.Rezervasyonlar.Add(rezervasyon);
            doluluklar.Add(new Dolu(masa.Id, kullanici.Id, rezervasyon.Baslangic, rezervasyon.Bitis));
            return rezervasyon;
        }

        void CheckInEkle(Rezervasyon rezervasyon, DateTime girisUtc, DateTime? cikisUtc)
        {
            rezervasyon.CheckInKayitlari.Add(new CheckInKaydi
            {
                CheckInZamani = girisUtc,
                CheckOutZamani = cikisUtc,
                IslemTuru = "CheckIn"
            });
        }

        // 1) Son 6 gün: günde 4 geçmiş rezervasyon (karışık durumlar).
        for (var gunOnce = 6; gunOnce >= 1; gunOnce--)
        {
            var gun = simdi.Date.AddDays(-gunOnce);
            var eklenen = 0;

            for (var deneme = 0; deneme < 100 && eklenen < 4; deneme++)
            {
                var masa = masalar[rastgele.Next(masalar.Count)];
                var kullanici = kullanicilar[rastgele.Next(kullanicilar.Count)];
                var sureSaat = rastgele.Next(1, 3); // 1 ya da 2 saat
                var saat = BaslangicSaatleri[rastgele.Next(BaslangicSaatleri.Length)];

                // Salonun çalışma saatleri içinde kal.
                if (saat + sureSaat > 23 ||
                    new TimeOnly(saat, 0) < masa.Salon.AcilisSaati ||
                    new TimeOnly(saat + sureSaat, 0) > masa.Salon.KapanisSaati)
                {
                    continue;
                }

                var baslangic = gun.AddHours(saat);
                var bitis = baslangic.AddHours(sureSaat);
                var baslangicUtc = RezervasyonServisi.YereldenUtc(baslangic);
                var bitisUtc = RezervasyonServisi.YereldenUtc(bitis);

                // Aynı masada ya da aynı öğrenciye üst üste rezervasyon olmasın.
                var cakisiyor = doluluklar.Any(d =>
                    (d.MasaId == masa.Id || d.KullaniciId == kullanici.Id) &&
                    d.BaslangicUtc < bitisUtc && baslangicUtc < d.BitisUtc);
                if (cakisiyor)
                {
                    continue;
                }

                var sans = rastgele.NextDouble();
                var durum = sans < 0.60 ? RezervasyonDurumu.Tamamlandi
                          : sans < 0.85 ? RezervasyonDurumu.Gelmedi
                          : RezervasyonDurumu.Iptal;

                var rezervasyon = Ekle(masa, kullanici, baslangic, bitis, durum);

                // Tamamlanan her rezervasyon check-in yapılmış demektir.
                if (durum == RezervasyonDurumu.Tamamlandi)
                {
                    CheckInEkle(rezervasyon, baslangicUtc.AddMinutes(rastgele.Next(0, 11)), bitisUtc);
                }

                eklenen++;
            }
        }

        // 2) Bugün: biri şu an Aktif (masa kırmızı), biri 1 saat sonra, biri 3 saat sonra Beklemede.
        var saatBasi = new DateTime(simdi.Year, simdi.Month, simdi.Day, simdi.Hour, 0, 0);
        var aktif = Ekle(masalar[0], kullanicilar[0], saatBasi, saatBasi.AddHours(2), RezervasyonDurumu.Aktif);
        CheckInEkle(aktif, aktif.Baslangic, null);

        var birSaatSonra = new DateTime(simdi.Year, simdi.Month, simdi.Day, simdi.Hour, simdi.Minute, 0).AddHours(1);
        Ekle(masalar[1], kullanicilar[1], birSaatSonra, birSaatSonra.AddHours(1), RezervasyonDurumu.Beklemede);

        var ucSaatSonra = birSaatSonra.AddHours(2);
        Ekle(masalar[2], kullanicilar[2], ucSaatSonra, ucSaatSonra.AddHours(1), RezervasyonDurumu.Beklemede);

        // Bugün erkenden gelmeyen biri (Admin panelindeki "bugün gelmeyen" kartı dolu görünsün).
        if (simdi.Hour >= 4)
        {
            var erken = new DateTime(simdi.Year, simdi.Month, simdi.Day, simdi.Hour, 0, 0).AddHours(-3);
            Ekle(masalar[2], kullanicilar[0], erken, erken.AddHours(1), RezervasyonDurumu.Gelmedi);
        }

        await db.SaveChangesAsync();
        logger.LogInformation("Demo verisi yüklendi: {Sayi} rezervasyon.", doluluklar.Count);
    }
}
