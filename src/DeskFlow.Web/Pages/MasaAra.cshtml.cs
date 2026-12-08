using DeskFlow.Web.Data;
using DeskFlow.Web.Models;
using DeskFlow.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace DeskFlow.Web.Pages
{
    public class MasaAraModel : PageModel
    {
        private readonly AppDbContext _db;
        private readonly RezervasyonServisi _rezervasyonServisi;

        public MasaAraModel(AppDbContext db, RezervasyonServisi rezervasyonServisi)
        {
            _db = db;
            _rezervasyonServisi = rezervasyonServisi;
        }

        [BindProperty(SupportsGet = true)]
        public DateOnly? Tarih { get; set; }

        [BindProperty(SupportsGet = true)]
        public TimeOnly? Baslangic { get; set; }

        [BindProperty(SupportsGet = true)]
        public TimeOnly? Bitis { get; set; }

        [BindProperty(SupportsGet = true)]
        public int? SalonId { get; set; }

        [BindProperty(SupportsGet = true)]
        public bool Prizli { get; set; }

        [BindProperty(SupportsGet = true)]
        public bool Sessiz { get; set; }

        public List<Salon> Salonlar { get; set; } = new();
        public List<Masa>? Sonuclar { get; set; } // null = henüz arama yapılmadı
        public string? Hata { get; set; }

        public async Task OnGetAsync()
        {
            Salonlar = await _db.Salonlar
                .Where(s => s.AktifMi)
                .OrderBy(s => s.Ad)
                .ToListAsync();

            // Sayfa ilk açıldığında arama yapma, formu doldur.
            if (!Request.Query.ContainsKey("Tarih"))
            {
                Tarih = DateOnly.FromDateTime(DateTime.Now.AddDays(1));
                Baslangic = new TimeOnly(10, 0);
                Bitis = new TimeOnly(12, 0);
                return;
            }

            if (Tarih is null || Baslangic is null || Bitis is null)
            {
                Hata = "Tarih, başlangıç ve bitiş saati zorunludur.";
                return;
            }

            var (hata, masalar) = await _rezervasyonServisi.BosMasalarAsync(
                Tarih.Value, Baslangic.Value, Bitis.Value, SalonId, Prizli, Sessiz);

            Hata = hata;
            if (hata is null)
            {
                Sonuclar = masalar;
            }
        }
    }
}