using System.Data;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Data.SqlClient;

namespace AkilliOtopark.Pages;

public class GorevliModel(IConfiguration configuration) : PageModel
{
    public List<ParkYeri> Yerler { get; } = [];
    public int Dolu => Yerler.Count(y => y.Plaka is not null);
    public int BosRezerve => Yerler.Count(y => y.Plaka is null && y.Rezerve);
    public List<AbonelikSatiri> Aboneler { get; } = [];
    public int AktifAbone => Aboneler.Count;

    public record AbonelikSatiri(string Plaka, string AdSoyad, int YerNo, string Plan, DateTime SonGun);
    public long Haftalik { get; private set; }
    public long Aylik { get; private set; }
    public long Tahsilat { get; private set; }
    public long Bekleyen => Yerler.Sum(y => y.Tutar);
    public long Kasa => Tahsilat + Haftalik + Aylik;
    public DateTime SimdiUtc { get; private set; }
    public ParkYeri? CikisOnayi { get; private set; }
    public IEnumerable<ParkYeri> IceridekiAraclar =>
        Yerler.Where(y => y.Plaka is not null).OrderByDescending(y => y.GirisUtc).ThenByDescending(y => y.HareketId);

    [TempData] public string? Mesaj { get; set; }
    public record ParkYeri(int No, string Tur, bool Rezerve, string? Plaka, bool Abone,
        DateTime? GirisUtc, int HareketId, int Saatlik, long Tutar)
    {
        public string DurumSinifi => Plaka is not null ? "dolu" : Rezerve ? "rezerve" : "musait";
        public string Durum => Plaka is not null ? "Dolu" : Rezerve ? "Ayrılmış" : "Müsait";
    }

    public static long UnixMs(DateTime utc) =>
        new DateTimeOffset(DateTime.SpecifyKind(utc, DateTimeKind.Utc)).ToUnixTimeMilliseconds();

    public async Task OnGetAsync()
    {
        const string sorgu = """
            DECLARE @Kilit int;
            EXEC @Kilit = sys.sp_getapplock @Resource=N'AkilliOtopark.YerTahsis',
                @LockMode='Shared', @LockOwner='Transaction', @LockTimeout=10000;
            IF @Kilit < 0 THROW 50001, N'Panel güncellenemedi. Tekrar deneyin.', 1;
            DECLARE @An datetime2 = SYSUTCDATETIME();
            DECLARE @Bugun date = CAST(DATEADD(hour, 3, @An) AS date);
            SELECT p.YerNo, p.YerTuru,
                   CAST(CASE WHEN EXISTS (SELECT 1 FROM dbo.Abonelik a WHERE a.YerNo = p.YerNo
                       AND a.Baslangic <= @Bugun AND a.BitisHaric > @Bugun) THEN 1 ELSE 0 END AS bit),
                   h.Plaka, CAST(CASE WHEN h.AbonelikId IS NULL THEN 0 ELSE 1 END AS bit),
                   h.GirisUtc, h.HareketId, h.SaatlikBedel, dbo.ParkTutari(h.GirisUtc, @An, h.SaatlikBedel)
            FROM dbo.ParkYeri p
            LEFT JOIN dbo.AracHareketi h ON h.YerNo = p.YerNo AND h.CikisUtc IS NULL
            ORDER BY p.YerNo;

            SELECT @An,
                COALESCE(SUM(CASE WHEN PlanTuru = N'Haftalık' THEN CAST(AbonelikBedeli AS bigint) END), 0),
                COALESCE(SUM(CASE WHEN PlanTuru = N'Aylık' THEN CAST(AbonelikBedeli AS bigint) END), 0),
                (SELECT COALESCE(SUM(TahsilEdilen), 0) FROM dbo.AracHareketi WHERE CikisUtc IS NOT NULL)
            FROM dbo.Abonelik;

            SELECT Plaka, MusteriAdi, YerNo, PlanTuru, DATEADD(day, -1, BitisHaric)
            FROM dbo.Abonelik
            WHERE Baslangic <= @Bugun AND BitisHaric > @Bugun
            ORDER BY AbonelikId DESC;
            """;
        await using var connection = new SqlConnection(configuration.GetConnectionString("Otopark"));
        await connection.OpenAsync();
        // tahsilat ve bekleyen tutarı aynı işlemde oku
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync();
        await using var command = new SqlCommand(sorgu, connection, transaction);
        await using (var reader = await command.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync())
            {
                Yerler.Add(new(reader.GetInt32(0), reader.GetString(1), reader.GetBoolean(2),
                    reader.IsDBNull(3) ? null : reader.GetString(3), reader.GetBoolean(4),
                    reader.IsDBNull(5) ? null : reader.GetDateTime(5), reader.IsDBNull(6) ? 0 : reader.GetInt32(6),
                    reader.IsDBNull(7) ? 0 : reader.GetInt32(7), reader.IsDBNull(8) ? 0 : reader.GetInt64(8)));
            }
            await reader.NextResultAsync();
            await reader.ReadAsync();
            SimdiUtc = reader.GetDateTime(0);
            Haftalik = reader.GetInt64(1);
            Aylik = reader.GetInt64(2);
            Tahsilat = reader.GetInt64(3);

            await reader.NextResultAsync();
            while (await reader.ReadAsync())
            {
                Aboneler.Add(new(reader.GetString(0), reader.GetString(1), reader.GetInt32(2),
                    reader.GetString(3), reader.GetDateTime(4)));
            }
        }
        await transaction.CommitAsync();
    }

    public Task<IActionResult> OnPostGirisAsync(string? plaka, string yerTuru) =>
        KaydetAsync(Plakalar.Temizle(plaka), true, yerTuru, null, null);

    public async Task<IActionResult> OnPostCikisAsync(string? plaka)
    {
        await OnGetAsync();
        var arac = Yerler.FirstOrDefault(y => y.Plaka == Plakalar.Temizle(plaka));
        if (arac is null)
        {
            Mesaj = "Bu plakaya ait açık giriş kaydı yok.";
            return RedirectToPage();
        }
        if (arac.Abone)
            return await KaydetAsync(arac.Plaka!, false, arac.Tur, arac.HareketId, 0);

        CikisOnayi = arac;
        return Page();
    }

    public Task<IActionResult> OnPostTahsilAsync(string plaka, int hareketId, long tutar) =>
        KaydetAsync(Plakalar.Temizle(plaka), false, "Standart", hareketId, tutar);

    private async Task<IActionResult> KaydetAsync(string plaka, bool giris, string yerTuru, int? hareketId, long? tutar)
    {
        if (giris && !Plakalar.Gecerli(plaka))
        {
            Mesaj = "Plakayı 41 ABC 123 biçiminde gir.";
            return RedirectToPage();
        }
        try
        {
            await using var connection = new SqlConnection(configuration.GetConnectionString("Otopark"));
            await connection.OpenAsync();
            await using var command = new SqlCommand("dbo.AracIslemi", connection) { CommandType = CommandType.StoredProcedure };
            command.Parameters.Add("@Plaka", SqlDbType.VarChar, 12).Value = plaka;
            command.Parameters.Add("@Giris", SqlDbType.Bit).Value = giris;
            command.Parameters.Add("@YerTuru", SqlDbType.VarChar, 10).Value = yerTuru;
            command.Parameters.Add("@HareketId", SqlDbType.Int).Value = (object?)hareketId ?? DBNull.Value;
            command.Parameters.Add("@OnaylananTutar", SqlDbType.BigInt).Value = (object?)tutar ?? DBNull.Value;
            Mesaj = (string?)await command.ExecuteScalarAsync();
        }
        catch (SqlException ex) when (ex.Number is >= 50001 and <= 50007)
        {
            Mesaj = ex.Message;
            if (ex.Number == 50007 && hareketId.HasValue)
            {
                await OnGetAsync();
                CikisOnayi = Yerler.FirstOrDefault(y => y.HareketId == hareketId.Value);
                if (CikisOnayi is not null) return Page();
            }
        }
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostOturumuKapatAsync()
    {
        await HttpContext.SignOutAsync();
        return RedirectToPage("/Index");
    }
}
