using System.ComponentModel.DataAnnotations;
using DeskFlow.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace DeskFlow.Web.Pages
{
    [Authorize]
    public class SifreDegistirModel : PageModel
    {
        private readonly UserManager<Kullanici> _userManager;
        private readonly SignInManager<Kullanici> _signInManager;

        public SifreDegistirModel(UserManager<Kullanici> userManager, SignInManager<Kullanici> signInManager)
        {
            _userManager = userManager;
            _signInManager = signInManager;
        }

        [BindProperty]
        public InputModel Input { get; set; } = new();

        public class InputModel
        {
            [Required(ErrorMessage = "Mevcut şifrenizi girin.")]
            [DataType(DataType.Password)]
            [Display(Name = "Mevcut şifre")]
            public string MevcutSifre { get; set; } = string.Empty;

            // Uzunluk/rakam/küçük harf kurallarını Identity (Program.cs) kontrol eder;
            // burada sadece boş olmasın ve tekrarı aynı olsun diye bakıyoruz.
            [Required(ErrorMessage = "Yeni şifreyi girin.")]
            [DataType(DataType.Password)]
            [Display(Name = "Yeni şifre")]
            public string YeniSifre { get; set; } = string.Empty;

            [Required(ErrorMessage = "Yeni şifreyi tekrar girin.")]
            [DataType(DataType.Password)]
            [Compare(nameof(YeniSifre), ErrorMessage = "Şifreler eşleşmiyor.")]
            [Display(Name = "Yeni şifre (tekrar)")]
            public string YeniSifreTekrar { get; set; } = string.Empty;
        }

        public void OnGet()
        {
        }

        public async Task<IActionResult> OnPostAsync()
        {
            if (!ModelState.IsValid)
            {
                return Page();
            }

            var kullanici = await _userManager.GetUserAsync(User);
            if (kullanici is null)
            {
                return Challenge();
            }

            // Mevcut şifre yanlışsa ya da yeni şifre kurallara uymuyorsa Identity hata döner;
            // mesajlar TurkceIdentityHatalari sayesinde Türkçe.
            var sonuc = await _userManager.ChangePasswordAsync(kullanici, Input.MevcutSifre, Input.YeniSifre);
            if (!sonuc.Succeeded)
            {
                foreach (var hata in sonuc.Errors)
                {
                    ModelState.AddModelError(string.Empty, hata.Description);
                }
                return Page();
            }

            // Şifre değişince güvenlik damgası (SecurityStamp) yenilenir; çerezi tazelemezsek
            // kullanıcı bir süre sonra kendiliğinden çıkış yapmış olur.
            await _signInManager.RefreshSignInAsync(kullanici);
            TempData["Basari"] = "Şifreniz değiştirildi.";
            return RedirectToPage("/Profil");
        }
    }
}
