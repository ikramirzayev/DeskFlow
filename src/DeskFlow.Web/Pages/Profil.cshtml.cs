using System.ComponentModel.DataAnnotations;
using DeskFlow.Web.Data;
using DeskFlow.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace DeskFlow.Web.Pages
{
    [Authorize]
    public class ProfilModel : PageModel
    {
        private readonly AppDbContext _db;
        private readonly UserManager<Kullanici> _userManager;
        private readonly SignInManager<Kullanici> _signInManager;

        public ProfilModel(
            AppDbContext db,
            UserManager<Kullanici> userManager,
            SignInManager<Kullanici> signInManager)
        {
            _db = db;
            _userManager = userManager;
            _signInManager = signInManager;
        }

        [BindProperty]
        public InputModel Input { get; set; } = new();

        public string Email { get; set; } = string.Empty;

        public DateTime KayitTarihi { get; set; }

        public int ToplamRezervasyon { get; set; }
        public int Tamamlanan { get; set; }
        public int Gelinmeyen { get; set; }
        public int IptalEdilen { get; set; }

        // Kurallar kayıt sayfasıyla aynı; e-posta değiştirilemez (giriş adı olarak kullanılıyor).
        public class InputModel
        {
            [Required(ErrorMessage = "Ad zorunludur.")]
            [StringLength(50, ErrorMessage = "Ad en fazla 50 karakter olabilir.")]
            [Display(Name = "Ad")]
            public string Ad { get; set; } = string.Empty;

            [Required(ErrorMessage = "Soyad zorunludur.")]
            [StringLength(50, ErrorMessage = "Soyad en fazla 50 karakter olabilir.")]
            [Display(Name = "Soyad")]
            public string Soyad { get; set; } = string.Empty;

            [Required(ErrorMessage = "Öğrenci numarası zorunludur.")]
            [RegularExpression(@"^\d{8,11}$", ErrorMessage = "Öğrenci numarası 8–11 haneli bir sayı olmalıdır.")]
            [Display(Name = "Öğrenci No")]
            public string OgrenciNo { get; set; } = string.Empty;
        }

        public async Task<IActionResult> OnGetAsync()
        {
            var kullanici = await _userManager.GetUserAsync(User);
            if (kullanici is null)
            {
                return Challenge();
            }

            Input = new InputModel
            {
                Ad = kullanici.Ad,
                Soyad = kullanici.Soyad,
                OgrenciNo = kullanici.OgrenciNo ?? string.Empty
            };

            await SayfaBilgileriniDoldurAsync(kullanici);
            return Page();
        }

        public async Task<IActionResult> OnPostAsync()
        {
            var kullanici = await _userManager.GetUserAsync(User);
            if (kullanici is null)
            {
                return Challenge();
            }

            // Aynı öğrenci numarası başka bir hesapta olamaz (kendisi hariç).
            var numaraKullanimda = await _db.Users.AnyAsync(u =>
                u.OgrenciNo == Input.OgrenciNo && u.Id != kullanici.Id);
            if (numaraKullanimda)
            {
                ModelState.AddModelError("Input.OgrenciNo", "Bu öğrenci numarası başka bir hesapta kayıtlı.");
            }

            if (!ModelState.IsValid)
            {
                await SayfaBilgileriniDoldurAsync(kullanici);
                return Page();
            }

            kullanici.Ad = Input.Ad.Trim();
            kullanici.Soyad = Input.Soyad.Trim();
            kullanici.OgrenciNo = Input.OgrenciNo.Trim();

            var sonuc = await _userManager.UpdateAsync(kullanici);
            if (!sonuc.Succeeded)
            {
                foreach (var hata in sonuc.Errors)
                {
                    ModelState.AddModelError(string.Empty, hata.Description);
                }
                await SayfaBilgileriniDoldurAsync(kullanici);
                return Page();
            }

            // Oturum çerezindeki bilgiler yenilensin; menüdeki "Merhaba, Ad" hemen güncellenir.
            await _signInManager.RefreshSignInAsync(kullanici);
            TempData["Basari"] = "Bilgileriniz güncellendi.";
            return RedirectToPage();
        }

        private async Task SayfaBilgileriniDoldurAsync(Kullanici kullanici)
        {
            Email = kullanici.Email ?? string.Empty;
            KayitTarihi = kullanici.KayitTarihi.ToLocalTime();

            // Tek sorguda duruma göre sayılar: her durumun kaç kez geçtiği.
            var sayilar = await _db.Rezervasyonlar
                .Where(r => r.KullaniciId == kullanici.Id)
                .GroupBy(r => r.Durum)
                .Select(g => new { Durum = g.Key, Sayi = g.Count() })
                .ToListAsync();

            int Say(RezervasyonDurumu durum) => sayilar.FirstOrDefault(s => s.Durum == durum)?.Sayi ?? 0;

            ToplamRezervasyon = sayilar.Sum(s => s.Sayi);
            Tamamlanan = Say(RezervasyonDurumu.Tamamlandi);
            Gelinmeyen = Say(RezervasyonDurumu.Gelmedi);
            IptalEdilen = Say(RezervasyonDurumu.Iptal);
        }
    }
}
