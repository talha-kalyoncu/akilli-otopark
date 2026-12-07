# Akıllı Otopark ve Rezerve Abonelik Yönetim Sistemi

Kocaeli Üniversitesi Teknoloji Fakültesi için kurguladığım kampüs otoparkı uygulaması. Haftalık veya aylık aboneliği olan sürücünün park yeri, aracı dışarıdayken de abonelik süresince kendisine ayrılır. Anlık müşterilere boş ve rezerve edilmemiş yerler atanır.

## Uygulama

- 120 standart ve 20 şarj istasyonlu park yeri
- Haftalık ve aylık abonelik, plakaya bağlı yer tahsisi
- Görevli panelinden araç giriş ve çıkışı, plaka arama ve aktif abone listesi
- Saatlik ücret hesabı ve tahsilat takibi

| Park yeri | Saatlik | Haftalık | Aylık |
| --- | ---: | ---: | ---: |
| Standart | 100 TL | 900 TL | 3.000 TL |
| Şarj istasyonlu | 125 TL | 1.200 TL | 4.000 TL |

Saatlik otopark ücreti başlayan saat üzerinden hesaplanır. Standart yerde 2 saat 30 dakika kalan bir anlık müşteri için tutar 300 TL olur. Şarj istasyonlu yer tarifesi park hakkını kapsar. Tahsilat görevli paneline kaydedilir.

## Mimari ve veri akışı

ASP.NET Core Razor Pages uygulaması (.NET 10) ve SQL Server 2022, Azure üzerindeki aynı Ubuntu sanal makinesinde Docker Compose ile çalışır. `database-init`, kurulum betiğini bir kez çalıştırır. SQL verileri `sql-data` biriminde saklanır.

```mermaid
flowchart TB
    browser[Tarayıcı]
    subgraph azure[Azure Ubuntu sanal makinesi]
        web["web · ASP.NET Core Razor Pages"]
        sql["sql · SQL Server 2022"]
        init[database-init]
        volume[(sql-data)]
        web -->|SQL sorgusu| sql
        sql -->|Sonuç| web
        init -->|Kurulum betiği| sql
        sql -->|Verileri sakla| volume
    end
    browser <-->|SSH tüneli üzerinden HTTP| web
```

## Araç giriş akışı

```mermaid
flowchart TD
    start[Plakayı gir] --> open{Açık giriş kaydı var mı?}
    open -->|Evet| deny[İsteği reddet]
    open -->|Hayır| member{Geçerli abonelik var mı?}
    member -->|Evet| reserved[Aboneye ayrılan yeri kontrol et]
    member -->|Hayır| free[İstenen türde boş ve rezerve edilmemiş yer ara]
    reserved --> available{Yer müsait mi?}
    free --> available
    available -->|Evet| save[Giriş kaydını oluştur]
    available -->|Hayır| deny
```

Yer tahsisi ile giriş kaydı SQL işlemi içinde yapılır. Filtreli benzersiz indeksler aynı plaka veya park yerine ikinci bir açık giriş kaydı eklenmesini engeller. Çıkışta görevli hesaplanan ücreti görür ve işlemi onaylar.

## Veritabanı ilişkileri

```mermaid
erDiagram
    ParkYeri ||--o{ Abonelik : tahsis_edilir
    ParkYeri ||--o{ AracHareketi : hareket_kaydi
    Abonelik o|--o{ AracHareketi : abonelikle_giris
    Tarife ||..o{ ParkYeri : yer_turune_gore
    Tarife {
        varchar YerTuru PK
        int Saatlik
        int Haftalik
        int Aylik
    }
    ParkYeri {
        int YerNo PK
        varchar YerTuru
    }
    Abonelik {
        int AbonelikId PK
        int YerNo FK
        varchar Plaka
        date Baslangic
        date BitisHaric
    }
    AracHareketi {
        int HareketId PK
        int YerNo FK
        int AbonelikId FK
        datetime2 GirisUtc
        datetime2 CikisUtc
        bigint TahsilEdilen
    }
```

`Tarife` tablosunda standart ve şarj istasyonlu yerlerin fiyatları `YerTuru` ile eşleştirilir. Anlık müşterinin araç hareketinde `AbonelikId` boş kalır.

## Park yerinin durumları

```mermaid
stateDiagram-v2
    state "Boş ve müsait" as Musait
    state "Boş ve aboneye ayrılmış" as Ayrilmis
    state "Dolu ve anlık müşteri" as Anlik
    state "Dolu ve abone" as Abone
    [*] --> Musait
    Musait --> Ayrilmis: Abonelik başlar
    Ayrilmis --> Musait: Abonelik süresi biter
    Musait --> Anlik: Anlık araç girer
    Anlik --> Musait: Araç çıkar
    Ayrilmis --> Abone: Abone aracı girer
    Abone --> Ayrilmis: Araç çıkar, abonelik sürüyor
    Abone --> Musait: Araç çıkar, abonelik bitmiş
```

## Performans deneyi

C# deney istemcisi, aynı Azure VM içinde görevli oturumunu kullanarak `/Gorevli` sayfasına istek gönderdi. 1, 5 ve 10 eşzamanlı istemci düzeyinde üçer koşu yapıldı. Her koşuda 100 istek gönderildi. Toplam **900 isteğin tamamı başarılı** oldu.

| Eşzamanlı istemci | İstek | Ortalama yanıt süresi | Koşuların p95 aralığı | Hata |
| ---: | ---: | ---: | ---: | ---: |
| 1 | 300 | 2,95 ms | 2,60–8,83 ms | 0 |
| 5 | 300 | 2,98 ms | 4,37–7,11 ms | 0 |
| 10 | 300 | 5,07 ms | 11,65–19,14 ms | 0 |

On istemcili koşular sırasında gözlenen en yüksek bellek kullanımı web konteynerinde 99,15 MiB, SQL konteynerinde 891,3 MiB oldu. Bu düzeyde iki kaynak örneği alındı. Deney, tek görevli oturumu üzerinden yapılan panel okumalarını kapsar.

## Kaynak kod

| Dosya veya klasör | İçerik |
| --- | --- |
| [`Pages/`](Pages/) | Razor Pages arayüzü ve sayfa işlemleri |
| [`database/Kurulum.sql`](database/Kurulum.sql) | Tablolar, indeksler, tarifeler ve işlem yordamları |
| [`compose.yaml`](compose.yaml) | Web, SQL Server ve ilk kurulum hizmetleri |
| [`Deney/`](Deney/) | C# performans istemcisi ve çalıştırma betiği |

## Kaynakça

- Geng ve Cassandras (2013). [Park yeri tahsisi ve rezervasyon üzerine çalışma](https://people.bu.edu/cgc/Published/TITSprint_09_13.pdf).
- Pham ve arkadaşları (2015). [Bulut tabanlı akıllı otopark çalışması](https://doi.org/10.1109/ACCESS.2015.2477299).

