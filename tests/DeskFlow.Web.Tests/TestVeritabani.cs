using DeskFlow.Web.Data;
using DeskFlow.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace DeskFlow.Web.Tests;

/// Her test kendi boş, bellekteki veritabanıyla çalışır; testler birbirini etkilemez.
/// Gerçek PostgreSQL'e dokunulmaz.
public static class TestVeritabani
{
    public const string Ogrenci1 = "ogrenci-1";
    public const string Ogrenci2 = "ogrenci-2";

    public static AppDbContext Olustur()
    {
        var ayarlar = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new AppDbContext(ayarlar);
    }

    /// 08:00–22:00 açık bir salon ve iki masa: A1 prizli, A2 sessiz bölgede.
    public static async Task<(Salon Salon, Masa A1, Masa A2)> SalonVeMasalarEkleAsync(AppDbContext db)
    {
        var salon = new Salon
        {
            Ad = "Test Salonu",
            Kat = 1,
            Kapasite = 20,
            AcilisSaati = new TimeOnly(8, 0),
            KapanisSaati = new TimeOnly(22, 0),
            AktifMi = true
        };
        var a1 = new Masa { MasaNo = "A1", Salon = salon, PrizliMi = true, QrKod = "TEST-A1", AktifMi = true };
        var a2 = new Masa { MasaNo = "A2", Salon = salon, SessizBolgeMi = true, QrKod = "TEST-A2", AktifMi = true };

        db.Salonlar.Add(salon);
        db.Masalar.AddRange(a1, a2);
        await db.SaveChangesAsync();
        return (salon, a1, a2);
    }

    /// Yarın, verilen saatte (yerel saat). Testlerin hangi gün çalıştığından bağımsız olsun diye.
    public static DateTime Yarin(int saat, int dakika = 0) =>
        DateTime.Today.AddDays(1).AddHours(saat).AddMinutes(dakika);
}
