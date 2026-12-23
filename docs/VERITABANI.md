# DeskFlow – Veritabanı Belgesi

DeskFlow PostgreSQL kullanır. Tablolar EF Core **Code First** ile C# model sınıflarından üretilir (`src/DeskFlow.Web/Models`, ayarlar `Data/AppDbContext.cs`, migration `Migrations/`). Veritabanı adı `deskflow`.

Tablolar iki gruptur:

- **Uygulama tabloları:** `Salonlar`, `Masalar`, `Rezervasyonlar`, `CheckInKayitlari`
- **Kimlik (ASP.NET Identity) tabloları:** `AspNetUsers` (kullanıcılar), `AspNetRoles` (roller), `AspNetUserRoles` ve diğer Identity tabloları

## ER diyagramı

```mermaid
erDiagram
    Salon ||--o{ Masa : "icerir"
    Masa ||--o{ Rezervasyon : "rezerve edilir"
    Kullanici ||--o{ Rezervasyon : "yapar"
    Rezervasyon ||--o{ CheckInKaydi : "check-in kaydi"

    Salon {
        int Id PK
        string Ad
        int Kat
        int Kapasite
        time AcilisSaati
        time KapanisSaati
        bool AktifMi
    }

    Masa {
        int Id PK
        string MasaNo "Salon icinde tekil"
        int SalonId FK
        double X
        double Y
        bool PrizliMi
        bool SessizBolgeMi
        string QrKod UK
        bool AktifMi
    }

    Kullanici {
        string Id PK "AspNetUsers"
        string Ad
        string Soyad
        string OgrenciNo
        datetime KayitTarihi
        string Email
    }

    Rezervasyon {
        int Id PK
        string KullaniciId FK
        int MasaId FK
        datetime Baslangic
        datetime Bitis
        string Durum
        datetime OlusturmaTarihi
    }

    CheckInKaydi {
        int Id PK
        int RezervasyonId FK
        datetime CheckInZamani
        datetime CheckOutZamani "bos olabilir"
        string IslemTuru
    }
```

> Diyagramdaki `Kullanici`, veritabanında `AspNetUsers` tablosudur. Rolleri (`Yonetici`, `Ogrenci`) `AspNetRoles` ve `AspNetUserRoles` tutar.

## Tablolar ve alanlar

### Salonlar
| Alan | Tür | Açıklama |
|---|---|---|
| `Id` | integer, PK | Otomatik artan |
| `Ad` | varchar(100) | Salon adı, zorunlu |
| `Kat` | integer | -2 ile 20 arası |
| `Kapasite` | integer | 1 ile 1000 arası |
| `AcilisSaati` / `KapanisSaati` | time | Rezervasyon bu saatlerin içinde olmalıdır |
| `AktifMi` | boolean | Kapalı salon rezervasyona açılmaz |

### Masalar
| Alan | Tür | Açıklama |
|---|---|---|
| `Id` | integer, PK | |
| `MasaNo` | varchar(20) | Örn. `A1` |
| `SalonId` | integer, FK → `Salonlar.Id` | Masanın salonu |
| `X`, `Y` | double precision | Salon planındaki konum |
| `PrizliMi` | boolean | Prizi var mı |
| `SessizBolgeMi` | boolean | Sessiz bölgede mi |
| `QrKod` | varchar(200) | Check-in için masanın QR kodu |
| `AktifMi` | boolean | Kapalı masa rezerve edilemez |

### Rezervasyonlar
| Alan | Tür | Açıklama |
|---|---|---|
| `Id` | integer, PK | |
| `KullaniciId` | text, FK → `AspNetUsers.Id` | Rezervasyonu yapan |
| `MasaId` | integer, FK → `Masalar.Id` | Rezerve edilen masa |
| `Baslangic`, `Bitis` | timestamptz | **UTC** saklanır, ekranda yerel saate çevrilir |
| `Durum` | varchar(20) | Metin olarak saklanır: `Beklemede`, `Aktif`, `Tamamlandi`, `Iptal`, `Gelmedi` |
| `OlusturmaTarihi` | timestamptz | Kayıt zamanı |

### CheckInKayitlari
| Alan | Tür | Açıklama |
|---|---|---|
| `Id` | integer, PK | |
| `RezervasyonId` | integer, FK → `Rezervasyonlar.Id` | Hangi rezervasyon |
| `CheckInZamani` | timestamptz | Giriş zamanı |
| `CheckOutZamani` | timestamptz, boş olabilir | Çıkış yapılmadıysa boş |
| `IslemTuru` | varchar(20) | Varsayılan `CheckIn` |

### AspNetUsers (Kullanici)
Identity'nin standart alanlarına (`Id`, `UserName`, `Email`, `PasswordHash` …) ek olarak: `Ad`, `Soyad`, `OgrenciNo` (boş olabilir), `KayitTarihi`. Şifre düz metin değil, **hash** olarak saklanır.

## İlişkiler (bire-çok)

| İlişki | Anlamı |
|---|---|
| Salon **1 – N** Masa | Bir salonda çok masa vardır, bir masa tek salona aittir. |
| Masa **1 – N** Rezervasyon | Bir masanın zaman içinde çok rezervasyonu olur. |
| Kullanıcı **1 – N** Rezervasyon | Bir öğrenci çok rezervasyon yapabilir. |
| Rezervasyon **1 – N** CheckInKaydi | Bir rezervasyonun check-in/check-out kayıtları tutulur. |

## Silme kuralları (cascade / restrict)

| Silinen | Bağlı kayıtlar | Kural | Sonuç |
|---|---|---|---|
| Salon | Masalar | **Cascade** | Salon silinince masaları da silinir. |
| Masa | Rezervasyonlar | **Restrict** | Rezervasyonu olan masa silinemez (veritabanı engeller). |
| Kullanıcı | Rezervasyonlar | **Restrict** | Rezervasyonu olan kullanıcı silinemez. |
| Rezervasyon | CheckInKayitlari | **Cascade** | Rezervasyon silinince check-in kayıtları da silinir. |

Sonuç olarak bir salonun masalarından **birinde bile rezervasyon varsa salon silinemez**: cascade masayı silmeye çalışır, rezervasyon yüzünden restrict engeller ve tüm silme işlemi geri alınır. Geçmiş kayıtların yanlışlıkla kaybolmaması için böyle tasarlandı. Rezervasyonlar normalde silinmez; iptalde `Durum` `Iptal` olur.

## Tekil (unique) indexler

| Index | Alanlar | Neden |
|---|---|---|
| `IX_Masalar_SalonId_MasaNo` | `SalonId` + `MasaNo` | Aynı salonda aynı masa numarası iki kez olmasın. Farklı salonlarda `A1` olabilir. |
| `IX_Masalar_QrKod` | `QrKod` | Her QR kod tek bir masayı göstermeli. |
| `UserNameIndex` (`AspNetUsers`) | `NormalizedUserName` | Kullanıcı adı tekil. |
| `RoleNameIndex` (`AspNetRoles`) | `NormalizedName` | Rol adı tekil. |

Ayrıca yabancı anahtarlar için hızlandırıcı indexler vardır: `IX_Rezervasyonlar_KullaniciId`, `IX_Rezervasyonlar_MasaId`, `IX_CheckInKayitlari_RezervasyonId`. E-posta adresinin tekilliği Identity ayarıyla (`RequireUniqueEmail`) uygulamada denetlenir.

## Veritabanında olmayan, uygulamada denetlenen kurallar

Şu kurallar `RezervasyonServisi` ve `CheckInServisi` içindedir, veritabanı kısıtı değildir:

- Aynı masaya çakışan saatte rezervasyon yapılamaz.
- Aynı öğrencinin aynı saatte iki rezervasyonu olamaz.
- Süre 30 dakika ile 4 saat arasında, aynı gün içinde, en fazla 7 gün sonrasına ve salonun açık olduğu saatler içinde olmalıdır.
- Check-in başlangıçtan 15 dakika önce ile 15 dakika sonra arasında yapılır. Gelmeyen `Gelmedi`, bitişi geçen `Aktif` rezervasyon `Tamamlandi` olur (`DurumGuncelleyici`, her dakika).

## "SQL tabloları nerede, nasıl gösterilir?" sorusunun cevabı

Tablolar elle SQL yazılarak oluşturulmadı. C# model sınıflarından **EF Core migration** ile üretilir:

1. Model sınıfları: `src/DeskFlow.Web/Models/` (örn. `Salon`, `Masa`, `Rezervasyon`).
2. Tablo ve ilişki ayarları: `src/DeskFlow.Web/Data/AppDbContext.cs`.
3. Oluşturulan SQL'e dönüşecek betik: `src/DeskFlow.Web/Migrations/…IlkMigration.cs`.
4. `dotnet ef database update` komutu bu migration'ı PostgreSQL'e uygular ve tabloları oluşturur.

Göstermek için **pgAdmin**: Servers → PostgreSQL → Databases → `deskflow` → Schemas → public → **Tables**. Bir tabloya sağ tıklayıp *View/Edit Data → All Rows* seçilir. Örnek sorgular (tablo adları çift tırnaklıdır):

```sql
-- Hangi salonda kaç masa var
SELECT s."Ad", COUNT(m."Id") AS masa_sayisi
FROM "Salonlar" s LEFT JOIN "Masalar" m ON m."SalonId" = s."Id"
GROUP BY s."Ad";

-- Son rezervasyonlar (öğrenci, salon, masa, durum)
SELECT u."Ad", u."Soyad", s."Ad" AS salon, m."MasaNo", r."Baslangic", r."Durum"
FROM "Rezervasyonlar" r
JOIN "AspNetUsers" u ON u."Id" = r."KullaniciId"
JOIN "Masalar" m ON m."Id" = r."MasaId"
JOIN "Salonlar" s ON s."Id" = m."SalonId"
ORDER BY r."Baslangic" DESC LIMIT 10;

-- Duruma göre rezervasyon sayısı
SELECT "Durum", COUNT(*) FROM "Rezervasyonlar" GROUP BY "Durum";
```

pgAdmin'de ER diyagramı için `deskflow` veritabanına sağ tıklayıp **ERD For Database** seçilebilir.
