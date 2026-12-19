using DeskFlow.Web.Data;
using DeskFlow.Web.Models;
using DeskFlow.Web.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorPages(o =>
{
    // Pages/Admin altındaki bütün sayfalar sadece yöneticiye açık.
    o.Conventions.AuthorizeFolder("/Admin", "YoneticiPolitikasi");
});

builder.Services.AddAuthorization(o =>
{
    o.AddPolicy("YoneticiPolitikasi", p => p.RequireRole(Roller.Yonetici));
});

builder.Services.AddDbContext<AppDbContext>(o =>
    o.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services.AddScoped<RezervasyonServisi>();
builder.Services.AddScoped<CheckInServisi>();

// Her dakika Gelmedi / Tamamlandi durumlarını günceller (içinde IServiceScopeFactory ile scope açar).
builder.Services.AddHostedService<DurumGuncelleyici>();

builder.Services
    .AddIdentity<Kullanici, IdentityRole>(o =>
    {
        o.Password.RequiredLength = 6;
        o.Password.RequireDigit = true;
        o.Password.RequireLowercase = true;
        o.Password.RequireUppercase = false;
        o.Password.RequireNonAlphanumeric = false;
        o.User.RequireUniqueEmail = true;
        o.Lockout.MaxFailedAccessAttempts = 5;
        o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
    })
    .AddEntityFrameworkStores<AppDbContext>()
    .AddErrorDescriber<TurkceIdentityHatalari>()
    .AddDefaultTokenProviders();

builder.Services.ConfigureApplicationCookie(o =>
{
    o.LoginPath = "/GirisYap";
    o.LogoutPath = "/CikisYap";
    o.AccessDeniedPath = "/YetkisizErisim";

    // /api ile başlayan isteklerde giriş sayfasına yönlendirme yapma:
    // giriş yoksa 401, yetki yoksa 403 dön.
    o.Events.OnRedirectToLogin = ctx =>
    {
        if (ctx.Request.Path.StartsWithSegments("/api"))
        {
            ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
        }
        else
        {
            ctx.Response.Redirect(ctx.RedirectUri);
        }
        return Task.CompletedTask;
    };
    o.Events.OnRedirectToAccessDenied = ctx =>
    {
        if (ctx.Request.Path.StartsWithSegments("/api"))
        {
            ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
        }
        else
        {
            ctx.Response.Redirect(ctx.RedirectUri);
        }
        return Task.CompletedTask;
    };
});

builder.Services.AddControllers();

// Swagger sadece geliştirme ortamında açılır. Web'de giriş cookie ile yapıldığı için
// siteye yönetici olarak giriş yapınca Swagger'da da yetkili olunur.
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(o =>
{
    o.SwaggerDoc("v1", new OpenApiInfo { Title = "DeskFlow API", Version = "v1" });
});

var app = builder.Build();

try
{
    await RolSeed.CalistirAsync(app.Services);
}
catch (Exception ex)
{
    app.Logger.LogWarning(ex, "Roller oluşturulamadı. Veritabanı hazır mı? (dotnet ef database update)");
}

// Demo verisi: sadece Development'ta, Rezervasyonlar boşken ve "Demo:Sifre" ayarlıysa yüklenir.
if (app.Environment.IsDevelopment())
{
    try
    {
        await DemoVeri.YukleAsync(app.Services);
    }
    catch (Exception ex)
    {
        app.Logger.LogWarning(ex, "Demo verisi yüklenemedi.");
    }
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();

// Gövdesi boş hata cevaplarında (ör. olmayan adres → 404) kullanıcıya Durum sayfası gösterilir.
// /api adresleri hariç: mobil uygulama ve Swagger kendi JSON cevabını almalı, HTML değil.
app.UseWhen(
    ctx => !ctx.Request.Path.StartsWithSegments("/api"),
    dal => dal.UseStatusCodePagesWithReExecute("/Durum/{0}"));

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();
app.MapRazorPages()
   .WithStaticAssets();

app.MapControllers();

app.Run();
