SET ANSI_NULLS ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET NUMERIC_ROUNDABORT OFF;
SET QUOTED_IDENTIFIER ON;
GO

USE master;
GO

IF DB_ID(N'AkilliOtoparkDb') IS NULL
    CREATE DATABASE AkilliOtoparkDb;
GO

USE AkilliOtoparkDb;
GO

IF OBJECT_ID(N'dbo.ParkYeri', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ParkYeri
    (
        YerNo int PRIMARY KEY CHECK (YerNo > 0)
    );
END;
GO

IF COL_LENGTH(N'dbo.ParkYeri', N'YerTuru') IS NULL
    ALTER TABLE dbo.ParkYeri ADD YerTuru varchar(10) NOT NULL
        CONSTRAINT DF_ParkYeri_YerTuru DEFAULT ('Standart')
        CONSTRAINT CK_ParkYeri_YerTuru CHECK (YerTuru IN ('Standart', 'Sarjli'));
GO

DECLARE @YerNo int = 1;

WHILE @YerNo <= 140
BEGIN
    IF NOT EXISTS (SELECT 1 FROM dbo.ParkYeri WHERE YerNo = @YerNo)
        INSERT INTO dbo.ParkYeri (YerNo, YerTuru)
        VALUES (@YerNo, CASE WHEN @YerNo <= 120 THEN 'Standart' ELSE 'Sarjli' END);

    SET @YerNo = @YerNo + 1;
END;

SELECT COUNT(*) AS ToplamParkYeri FROM dbo.ParkYeri;

USE AkilliOtoparkDb;
GO

IF OBJECT_ID(N'dbo.Abonelik', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Abonelik
    (
        AbonelikId int IDENTITY(1,1) PRIMARY KEY,
        MusteriAdi nvarchar(100) NOT NULL,
        Plaka varchar(12) NOT NULL,
        YerNo int NOT NULL REFERENCES dbo.ParkYeri(YerNo),
        PlanTuru nvarchar(10) NOT NULL
            CHECK (PlanTuru IN (N'Haftalık', N'Aylık')),
        Baslangic date NOT NULL,
        BitisHaric date NOT NULL,
        CHECK (BitisHaric > Baslangic)
    );
END;
GO

USE AkilliOtoparkDb;
GO

IF OBJECT_ID(N'dbo.AracHareketi', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.AracHareketi
    (
        HareketId int IDENTITY(1,1) PRIMARY KEY,
        Plaka varchar(12) NOT NULL,
        YerNo int NOT NULL REFERENCES dbo.ParkYeri(YerNo),
        AbonelikId int NULL REFERENCES dbo.Abonelik(AbonelikId),
        GirisUtc datetime2 NOT NULL DEFAULT SYSUTCDATETIME(),
        CikisUtc datetime2 NULL
    );

END;
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.AracHareketi') AND name = N'UX_AracHareketi_AcikPlaka')
    CREATE UNIQUE INDEX UX_AracHareketi_AcikPlaka
        ON dbo.AracHareketi(Plaka) WHERE CikisUtc IS NULL;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.AracHareketi') AND name = N'UX_AracHareketi_AcikYer')
    CREATE UNIQUE INDEX UX_AracHareketi_AcikYer
        ON dbo.AracHareketi(YerNo) WHERE CikisUtc IS NULL;
GO

IF OBJECT_ID(N'dbo.Tarife', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Tarife (
        YerTuru varchar(10) PRIMARY KEY,
        Saatlik int NOT NULL CHECK (Saatlik > 0),
        Haftalik int NOT NULL CHECK (Haftalik > 0),
        Aylik int NOT NULL CHECK (Aylik > 0)
    );
END;
GO
IF NOT EXISTS (SELECT 1 FROM dbo.Tarife WHERE YerTuru = 'Standart')
    INSERT dbo.Tarife VALUES ('Standart', 100, 900, 3000);
IF NOT EXISTS (SELECT 1 FROM dbo.Tarife WHERE YerTuru = 'Sarjli')
    INSERT dbo.Tarife VALUES ('Sarjli', 125, 1200, 4000);
GO

IF COL_LENGTH('dbo.Abonelik', 'Telefon') IS NULL
    ALTER TABLE dbo.Abonelik ADD Telefon varchar(10) NULL;
IF COL_LENGTH('dbo.Abonelik', 'AbonelikBedeli') IS NULL
    ALTER TABLE dbo.Abonelik ADD AbonelikBedeli int NULL;
IF COL_LENGTH('dbo.AracHareketi', 'SaatlikBedel') IS NULL
    ALTER TABLE dbo.AracHareketi ADD SaatlikBedel int NULL;
IF COL_LENGTH('dbo.AracHareketi', 'TahsilEdilen') IS NULL
    ALTER TABLE dbo.AracHareketi ADD TahsilEdilen bigint NULL;
GO
-- eski açık kayıtların giriş saati korunur
UPDATE h SET SaatlikBedel = CASE WHEN h.AbonelikId IS NULL THEN t.Saatlik ELSE 0 END
FROM dbo.AracHareketi h
JOIN dbo.ParkYeri p ON p.YerNo = h.YerNo
JOIN dbo.Tarife t ON t.YerTuru = p.YerTuru
WHERE h.CikisUtc IS NULL AND h.SaatlikBedel IS NULL;
GO

CREATE OR ALTER FUNCTION dbo.ParkTutari(@giris datetime2, @an datetime2, @saatlik int)
RETURNS bigint
AS
BEGIN
    DECLARE @saat int = DATEDIFF(hour, @giris, @an);
    IF DATEADD(hour, @saat, @giris) < @an SET @saat += 1;
    RETURN CAST(CASE WHEN @saat < 1 THEN 1 ELSE @saat END AS bigint) * @saatlik;
END;
GO

-- saat sınırında ve sonrasında ücreti kontrol et
DECLARE @TestGiris datetime2 = '2026-01-01T13:27:59.9000000';
IF dbo.ParkTutari(@TestGiris, @TestGiris, 100) <> 100
    OR dbo.ParkTutari(@TestGiris, DATEADD(hour, 1, @TestGiris), 100) <> 100
    OR dbo.ParkTutari(@TestGiris, DATEADD(minute, 61, @TestGiris), 100) <> 200
    OR dbo.ParkTutari(@TestGiris, DATEADD(minute, 150, @TestGiris), 100) <> 300
    OR dbo.ParkTutari(@TestGiris, DATEADD(minute, 150, @TestGiris), 125) <> 375
    OR dbo.ParkTutari(@TestGiris, DATEADD(minute, 150, @TestGiris), 0) <> 0
    THROW 50100, N'Saatlik park ücreti kontrolü başarısız.', 1;
GO

CREATE OR ALTER PROCEDURE dbo.AracIslemi
    @Plaka varchar(12),
    @Giris bit,
    @YerTuru varchar(10) = 'Standart',
    @HareketId int = NULL,
    @OnaylananTutar bigint = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    BEGIN TRANSACTION;

    DECLARE @KilitSonucu int;
    EXEC @KilitSonucu = sys.sp_getapplock
        @Resource = N'AkilliOtopark.YerTahsis',
        @LockMode = 'Exclusive',
        @LockOwner = 'Transaction',
        @LockTimeout = 5000;

    IF @KilitSonucu < 0
        THROW 50001, N'İşlem şu anda yapılamadı. Tekrar dene.', 1;

    IF @Giris = 1 AND (@YerTuru IS NULL OR @YerTuru NOT IN ('Standart', 'Sarjli'))
        THROW 50006, N'Geçerli bir park türü seç.', 1;

    IF @Giris = 0
    BEGIN
        DECLARE @Cikis datetime2 = SYSUTCDATETIME(), @Tutar bigint;
        SELECT @Tutar = dbo.ParkTutari(GirisUtc, @Cikis, SaatlikBedel)
        FROM dbo.AracHareketi
        WHERE HareketId = @HareketId AND Plaka = @Plaka AND CikisUtc IS NULL;
        IF @Tutar IS NULL
            THROW 50002, N'Bu plakaya ait açık giriş kaydı yok.', 1;

        IF @OnaylananTutar IS NULL OR @Tutar <> @OnaylananTutar
            THROW 50007, N'Yeni saat dilimi başladı. Güncel tutarı kontrol edip çıkışı onayla.', 1;
        UPDATE dbo.AracHareketi SET CikisUtc = @Cikis, TahsilEdilen = @Tutar
        WHERE HareketId = @HareketId;
        COMMIT;
        SELECT CASE WHEN @Tutar = 0 THEN N'Abone çıkışı kaydedildi.'
                    ELSE CONCAT(@Tutar, N' TL tahsil edildi. Çıkış kaydedildi.') END;
        RETURN;
    END;

    IF EXISTS (
        SELECT 1 FROM dbo.AracHareketi
        WHERE Plaka = @Plaka AND CikisUtc IS NULL
    )
        THROW 50003, N'Bu araç zaten içeride.', 1;

    -- Türkiye saatine göre bugünü bul
    DECLARE @Bugun date = CAST(DATEADD(hour, 3, SYSUTCDATETIME()) AS date);
    DECLARE @YerNo int, @AbonelikId int;

    SELECT TOP (1) @YerNo = YerNo, @AbonelikId = AbonelikId
    FROM dbo.Abonelik
    WHERE Plaka = @Plaka AND Baslangic <= @Bugun AND BitisHaric > @Bugun
    ORDER BY AbonelikId;

    IF @AbonelikId IS NULL
    BEGIN
        SELECT TOP (1) @YerNo = p.YerNo
        FROM dbo.ParkYeri AS p
        WHERE p.YerTuru = @YerTuru AND NOT EXISTS (
            SELECT 1 FROM dbo.AracHareketi AS h
            WHERE h.YerNo = p.YerNo AND h.CikisUtc IS NULL
        )
        AND NOT EXISTS (
            SELECT 1 FROM dbo.Abonelik AS a
            WHERE a.YerNo = p.YerNo
              AND a.Baslangic <= @Bugun AND a.BitisHaric > @Bugun
        )
        ORDER BY p.YerNo;
    END;

    IF @YerNo IS NULL
        THROW 50004, N'Anlık müşteriler için müsait park yeri yok.', 1;

    IF EXISTS (
        SELECT 1 FROM dbo.AracHareketi
        WHERE YerNo = @YerNo AND CikisUtc IS NULL
    )
        THROW 50005, N'Aboneliğe ayrılan yerde hâlâ bir araç var.', 1;

    INSERT INTO dbo.AracHareketi (Plaka, YerNo, AbonelikId, SaatlikBedel)
    SELECT @Plaka, p.YerNo, @AbonelikId, CASE WHEN @AbonelikId IS NULL THEN t.Saatlik ELSE 0 END
    FROM dbo.ParkYeri p JOIN dbo.Tarife t ON t.YerTuru = p.YerTuru WHERE p.YerNo = @YerNo;
    IF @@ROWCOUNT <> 1 THROW 50006, N'Yer için tarife bulunamadı.', 1;

    COMMIT;
    SELECT CONCAT(N'Giriş kaydedildi. Park yeri: ', @YerNo);
END;
GO

USE AkilliOtoparkDb;
GO

CREATE OR ALTER PROCEDURE dbo.AbonelikOlustur
    @MusteriAdi nvarchar(100),
    @Plaka varchar(12),
    @Plan nvarchar(10),
    @YerTuru varchar(10) = 'Standart',
    @Telefon varchar(10) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    IF @YerTuru IS NULL OR @YerTuru NOT IN ('Standart', 'Sarjli')
        THROW 50015, N'Geçerli bir park türü seç.', 1;

    IF @Plan IS NULL OR @Plan NOT IN (N'Haftalık', N'Aylık')
        THROW 50010, N'Geçerli bir abonelik planı seç.', 1;

    BEGIN TRANSACTION;

    DECLARE @KilitSonucu int;
    EXEC @KilitSonucu = sys.sp_getapplock
        @Resource = N'AkilliOtopark.YerTahsis',
        @LockMode = 'Exclusive',
        @LockOwner = 'Transaction',
        @LockTimeout = 5000;

    IF @KilitSonucu < 0
        THROW 50011, N'İşlem meşgul. Biraz sonra tekrar dene.', 1;

    DECLARE @Baslangic date = CAST(DATEADD(hour, 3, SYSUTCDATETIME()) AS date);
    DECLARE @BitisHaric date = CASE @Plan
        WHEN N'Haftalık' THEN DATEADD(day, 7, @Baslangic)
        ELSE DATEADD(month, 1, @Baslangic)
    END;

    IF EXISTS (
        SELECT 1 FROM dbo.Abonelik
        WHERE Plaka = @Plaka AND Baslangic < @BitisHaric AND BitisHaric > @Baslangic
    )
        THROW 50012, N'Bu plakaya ait çakışan bir abonelik var.', 1;

    IF EXISTS (
        SELECT 1 FROM dbo.AracHareketi WHERE Plaka = @Plaka AND CikisUtc IS NULL
    )
        THROW 50013, N'Abonelik oluşturmadan önce aracın çıkış kaydını yap.', 1;

    DECLARE @YerNo int;
    SELECT TOP (1) @YerNo = p.YerNo
    FROM dbo.ParkYeri AS p
    WHERE p.YerTuru = @YerTuru AND NOT EXISTS (
        SELECT 1 FROM dbo.AracHareketi AS h
        WHERE h.YerNo = p.YerNo AND h.CikisUtc IS NULL
    )
    AND NOT EXISTS (
        SELECT 1 FROM dbo.Abonelik AS a
        WHERE a.YerNo = p.YerNo
          AND a.Baslangic < @BitisHaric AND a.BitisHaric > @Baslangic
    )
    ORDER BY p.YerNo;

    IF @YerNo IS NULL
        THROW 50014, N'Bu dönem için tahsis edilebilecek boş park yeri yok.', 1;

    DECLARE @Bedel int = (SELECT CASE WHEN @Plan = N'Haftalık' THEN Haftalik ELSE Aylik END
                          FROM dbo.Tarife WHERE YerTuru = @YerTuru);
    IF @Bedel IS NULL THROW 50015, N'Abonelik tarifesi bulunamadı.', 1;
    INSERT INTO dbo.Abonelik (MusteriAdi, Plaka, YerNo, PlanTuru, Baslangic, BitisHaric, Telefon, AbonelikBedeli)
    VALUES (@MusteriAdi, @Plaka, @YerNo, @Plan, @Baslangic, @BitisHaric, @Telefon, @Bedel);

    COMMIT;
    SELECT @YerNo, @Baslangic, DATEADD(day, -1, @BitisHaric), @Bedel;
END;
GO

USE master;
GO
IF SUSER_ID(N'otopark_app') IS NULL
    CREATE LOGIN otopark_app WITH PASSWORD = '$(AppPassword)', CHECK_POLICY = ON;
GO
USE AkilliOtoparkDb;
GO
IF USER_ID(N'otopark_app') IS NULL
    CREATE USER otopark_app FOR LOGIN otopark_app;
GRANT SELECT ON dbo.Tarife TO otopark_app;
GRANT EXECUTE ON dbo.ParkTutari TO otopark_app;
GRANT SELECT ON dbo.ParkYeri TO otopark_app;
GRANT SELECT ON dbo.Abonelik TO otopark_app;
GRANT SELECT ON dbo.AracHareketi TO otopark_app;
GRANT EXECUTE ON dbo.AracIslemi TO otopark_app;
GRANT EXECUTE ON dbo.AbonelikOlustur TO otopark_app;
GO
