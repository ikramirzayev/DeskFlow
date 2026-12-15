using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace DeskFlow.Web.Pages
{
    // Program.cs'teki UseStatusCodePagesWithReExecute("/Durum/{0}") hata kodunu buraya gönderir.
    // Adres değişmez; kullanıcı yazdığı adreste kalır, sadece içerik bu sayfa olur.
    [AllowAnonymous]
    public class DurumModel : PageModel
    {
        public int Kod { get; set; }
        public string Baslik { get; set; } = string.Empty;
        public string Aciklama { get; set; } = string.Empty;

        public void OnGet(int kod)
        {
            Kod = kod;
            (Baslik, Aciklama) = kod switch
            {
                404 => ("Sayfa bulunamadı", "Aradığınız sayfa taşınmış ya da hiç var olmamış olabilir."),
                403 => ("Bu sayfaya erişim yetkiniz yok", "Bu bölüm yalnızca yetkili kullanıcılara açıktır."),
                400 => ("Geçersiz istek", "Gönderilen bilgiler anlaşılamadı. Lütfen tekrar deneyin."),
                _ => ("Bir sorun oluştu", "İsteğiniz işlenirken beklenmeyen bir durum oluştu.")
            };
        }
    }
}
