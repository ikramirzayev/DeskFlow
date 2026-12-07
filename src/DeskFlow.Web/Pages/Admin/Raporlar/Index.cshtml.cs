using DeskFlow.Web.Data;
using DeskFlow.Web.Models;
using DeskFlow.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace DeskFlow.Web.Pages.Admin.Raporlar;

// Yetki: Program.cs'teki AuthorizeFolder("/Admin", "YoneticiPolitikasi") bu sayfayı da korur.
public class IndexModel : PageModel
{
    private const int VarsayilanGun = 7;
    private const int EnFazlaGun = 366;

    private readonly AppDbContext _db;

    public IndexModel(AppDbContext db)
    {
        _db = db;
    }

    // Filtreler adres çubuğundan gelir (?Baslangic=2026-12-01&Bitis=2026-12-07).
    [BindProperty(SupportsGet = true)]
    public DateOnly? Baslangic { get; set; }

    [BindProperty(SupportsGet = true)]
    public DateOnly? Bitis { get; set; }

    public int ToplamRezervasyon { get; set; }

    /// Gelmedi / (Gelmedi + Aktif + Tamamlandi), yüzde olarak. Payda 0 ise 0.
    public double GelmemeOrani { get; set; }

    public int GelmeyenSayisi { get; set; }

    /// Örn. "14:00 – 15:00". Hiç rezervasyon yoksa "-".
    public string EnYogunSaat { get; set; } = "-";

    public List<string> GunEtiketleri { get; set; } = new();
    public List<int> GunlukSayilar { get; set; } = new();
    public List<string> SalonAdlari { get; set; } = new();
    public List<int> SalonSayilari { get; set; } = new();

    public async Task OnGetAsync()
    {
        var bugun = DateOnly.FromDateTime(DateTime.Now);
        var bitis = Bitis ?? bugun;
        var baslangic = Baslangic ?? bitis.AddDays(-(VarsayilanGun - 1));

        if (bitis < baslangic)
        {
            ModelState.AddModelError(string.Empty, "Bitiş tarihi başlangıç tarihinden önce olamaz. Son 7 gün gösteriliyor.");
            bitis = bugun;
            baslangic = bitis.AddDays(-(VarsayilanGun - 1));
        }
        else if (bitis.DayNumber - baslangic.DayNumber + 1 > EnFazlaGun)
        {
            ModelState.AddModelError(string.Empty, $"En fazla {EnFazlaGun} günlük aralık seçilebilir. Son 7 gün gösteriliyor.");
            bitis = bugun;
            baslangic = bitis.AddDays(-(VarsayilanGun - 1));
        }

        // Formda seçili tarihler gerçekte gösterilen aralığı göstersin.
        Baslangic = baslangic;
        Bitis = bitis;

        // Seçilen günler yerel saate göre; veritabanında UTC tutulduğu için sınırlar UTC'ye çevrilir.
        var baslangicUtc = RezervasyonServisi.YereldenUtc(baslangic.ToDateTime(TimeOnly.MinValue));
        var bitisUtc = RezervasyonServisi.YereldenUtc(bitis.AddDays(1).ToDateTime(TimeOnly.MinValue));

        // İptal edilen rezervasyonlar hiçbir hesaba girmez.
        var kayitlar = await _db.Rezervasyonlar
            .AsNoTracking()
            .Where(r => r.Baslangic >= baslangicUtc && r.Baslangic < bitisUtc &&
                        r.Durum != RezervasyonDurumu.Iptal)
            .Select(r => new { r.Baslangic, r.Durum, SalonAdi = r.Masa.Salon.Ad, SalonId = r.Masa.SalonId })
            .ToListAsync();

        var yerel = kayitlar
            .Select(r => new { Zaman = r.Baslangic.ToLocalTime(), r.Durum, r.SalonAdi, r.SalonId })
            .ToList();

        ToplamRezervasyon = yerel.Count;

        // Gün gün sayılar (rezervasyonu olmayan günler 0 olarak görünür).
        var gunlukSayilar = yerel
            .GroupBy(r => DateOnly.FromDateTime(r.Zaman))
            .ToDictionary(g => g.Key, g => g.Count());

        for (var gun = baslangic; gun <= bitis; gun = gun.AddDays(1))
        {
            GunEtiketleri.Add(gun.ToString("dd.MM"));
            GunlukSayilar.Add(gunlukSayilar.GetValueOrDefault(gun));
        }

        // Salon bazında sayılar (rezervasyonu olmayan salonlar da 0 ile listelenir).
        var salonlar = await _db.Salonlar.AsNoTracking().OrderBy(s => s.Ad).ToListAsync();
        var salonSayilari = yerel.GroupBy(r => r.SalonId).ToDictionary(g => g.Key, g => g.Count());
        foreach (var salon in salonlar)
        {
            SalonAdlari.Add(salon.Ad);
            SalonSayilari.Add(salonSayilari.GetValueOrDefault(salon.Id));
        }

        // Gelmeme oranı.
        GelmeyenSayisi = yerel.Count(r => r.Durum == RezervasyonDurumu.Gelmedi);
        var payda = yerel.Count(r =>
            r.Durum == RezervasyonDurumu.Gelmedi ||
            r.Durum == RezervasyonDurumu.Aktif ||
            r.Durum == RezervasyonDurumu.Tamamlandi);
        GelmemeOrani = payda == 0 ? 0 : Math.Round(GelmeyenSayisi * 100.0 / payda, 1);

        // En yoğun saat: başlangıç saatine göre grupla; eşitlikte erken saat.
        var enYogun = yerel
            .GroupBy(r => r.Zaman.Hour)
            .OrderByDescending(g => g.Count())
            .ThenBy(g => g.Key)
            .FirstOrDefault();
        if (enYogun is not null)
        {
            EnYogunSaat = $"{enYogun.Key:00}:00 – {(enYogun.Key + 1) % 24:00}:00";
        }
    }
}
