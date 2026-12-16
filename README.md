# DeskFlow

**Akıllı Çalışma Alanı ve Kütüphane Masa Rezervasyon Sistemi**

DeskFlow, üniversite kütüphanesi ve çalışma salonlarındaki masaların anlık doluluğunu kat planı üzerinde gösteren, masaların önceden rezerve edilmesini ve masadaki QR kod okutularak check-in yapılmasını sağlayan bir web portalıdır.

> BLM4581 Ağ Tabanlı Teknolojiler ve Uygulamaları – 2026–2027 Güz dönem projesi

## Ekip

| Ad Soyad | GitHub |
|---|---|
| İkram İRZAYEV | [@ikramirzayev](https://github.com/ikramirzayev) |
| Ali KARA | [@Ali-kara-hub](https://github.com/Ali-kara-hub) |
| Zeynep Şevval YILDIZ | [@zyldzz](https://github.com/zyldzz) |

## Teknolojiler

- ASP.NET Core Razor Pages (.NET 10)
- Entity Framework Core (Code First, migration)
- PostgreSQL (Npgsql)
- ASP.NET Core Identity (Yönetici ve Öğrenci rolleri)
- Web API + Swagger
- Bootstrap 5

## Proje yapısı

```
DeskFlow/
├── DeskFlow.sln
└── src/
    └── DeskFlow.Web/        # Razor Pages uygulaması (sayfalar, API, veri erişimi)
```

## Kurulum

### Gereksinimler

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- [PostgreSQL](https://www.postgresql.org/download/) (16 veya üzeri)
- EF Core komut satırı aracı: `dotnet tool install --global dotnet-ef`

### 1. Depoyu klonlayın

```bash
git clone https://github.com/ikramirzayev/DeskFlow.git
cd DeskFlow
```

### 2. Veritabanı bağlantısını ayarlayın

Veritabanı şifresi **depoya konmaz**. `appsettings.json` içindeki `DefaultConnection` boş bırakılmıştır; her geliştirici kendi bağlantı dizesini [User Secrets](https://learn.microsoft.com/aspnet/core/security/app-secrets) ile kendi bilgisayarında tutar:

```bash
cd src/DeskFlow.Web
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=deskflow;Username=postgres;Password=SIFRENIZ"
dotnet user-secrets set "VarsayilanYonetici:Sifre" "yonetici1"
```

Uygulama ilk açıldığında `Yonetici` ve `Ogrenci` rolleri ile `yonetici@deskflow.local` adresli bir yönetici hesabı otomatik oluşturulur. Yönetici şifresi user-secrets'tan okunur (en az 6 karakter, bir rakam ve bir küçük harf içermeli).

### 3. Veritabanını oluşturun (migration)

```bash
dotnet ef database update
```

### 4. Uygulamayı çalıştırın

```bash
dotnet run
```

Uygulama `https://localhost:7176` (veya `http://localhost:5080`) adresinde açılır.

Yönetici paneli: `/Admin` (yalnızca `Yonetici` rolü). Varsayılan yönetici: `yonetici@deskflow.local`.

### Demo verisi (isteğe bağlı, sunum için)

Raporlar, Admin panelindeki doluluk ve salon detayındaki renkler dolu görünsün diye örnek veri yüklenebilir. Demo için şu ayarı yapın (şifre en az 6 karakter, bir rakam ve bir küçük harf içermeli):

```bash
cd src/DeskFlow.Web
dotnet user-secrets set "Demo:Sifre" "demo123"
```

Uygulama **sadece Development ortamında** ve `Rezervasyonlar` tablosu **boşsa** şunları ekler: 3 öğrenci hesabı (`ayse.yilmaz@`, `mehmet.demir@`, `zeynep.kaya@ogr.deskflow.local`; şifre `Demo:Sifre`), son 6 güne yayılmış 24 geçmiş rezervasyon (Tamamlandi, Gelmedi, Iptal; tamamlananlarda check-in kaydı), bugün için biri şu an `Aktif`, ikisi sonraya `Beklemede` rezervasyon. Salon ve masa daha önce eklenmiş olmalıdır. Demo şifresi depoya konmaz; `Demo:Sifre` yoksa hiçbir şey eklenmez.

Veriyi sıfırlamak için: `dotnet ef database drop`, `dotnet ef database update`, `dotnet run`.

### Web API ve Swagger

Geliştirme ortamında Swagger arayüzü `http://localhost:5080/swagger` adresindedir.

Web'de giriş cookie ile yapıldığı için Swagger'da yetkili olmak için önce siteye (`/GirisYap`) yönetici olarak giriş yapın, sonra aynı tarayıcıda Swagger'ı açın. JWT gerekmez.

| Yöntem | Adres | Yetki | Açıklama |
|---|---|---|---|
| GET | `/api/masalar` | Herkes | Masa listesi. Filtreler: `?salonId=1&prizli=true&sessiz=true` |
| GET | `/api/masalar/{id}` | Herkes | Tek masa, bulunamazsa 404 |
| POST | `/api/masalar` | Yönetici | Masa ekler (201). Aynı salonda aynı numara varsa 400 |
| PUT | `/api/masalar/{id}` | Yönetici | Masayı günceller |
| DELETE | `/api/masalar/{id}` | Yönetici | Masayı siler (204). Rezervasyonu varsa 409 |

Rezervasyon uç noktaları (hepsi giriş gerektirir):

| Yöntem | Adres | Açıklama |
|---|---|---|
| GET | `/api/rezervasyonlar/benim` | Giriş yapan kullanıcının rezervasyonları |
| POST | `/api/rezervasyonlar` | Rezervasyon oluşturur (201). Kural hatasında 400, masa/saat çakışmasında 409. Gövde: `{"masaId":5,"baslangic":"2026-11-27T10:00:00","bitis":"2026-11-27T12:00:00"}` (yerel saat, `Z` olmadan) |
| DELETE | `/api/rezervasyonlar/{id}` | Rezervasyonu iptal eder (204, kayıt silinmez, durumu İptal olur). Kayıt yoksa 404, başkasınınsa 403, başlamışsa 409 |
| GET | `/api/salonlar/{id}/doluluk?tarih=2026-11-27` | O gün salondaki her masanın dolu saat aralıkları |

Check-in (giriş gerektirir):

| Yöntem | Adres | Açıklama |
|---|---|---|
| POST | `/api/checkin` | Gövde: `{"qrKod":"DF-S1-M03"}`. Başarılıysa 200 (rezervasyon Aktif olur, CheckInKayitlari'na kayıt düşer). Masa yoksa 404; bekleyen rezervasyon yok / erken geldi / geç kaldı ise 409 |

Check-in penceresi başlangıçtan 15 dk önce ile 15 dk sonra arasıdır. `DurumGuncelleyici` her dakika: başlangıcından 15 dk geçmiş ve check-in yapılmamış rezervasyonları `Gelmedi`, bitişi geçmiş `Aktif` rezervasyonları `Tamamlandi` yapar.

`/api` ile başlayan isteklerde giriş yoksa 401, yetki yoksa 403 döner (giriş sayfasına yönlendirilmez).

## Çalışma kuralları

- Herkes kendi GitHub hesabıyla commit ve push yapar.
- Her hafta en az bir kez push yapılır.
- Push yapmadan önce `git pull` ile güncel kodu alın.
- Şifre, bağlantı dizesi, API anahtarı gibi bilgiler asla commit edilmez.
- Commit mesajları kısa ve açıklayıcı olur (ör. `Salon CRUD sayfaları eklendi`).
