using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;

namespace AkilliOtopark;

public record Tarife(string Tur, int Saatlik, int Haftalik, int Aylik)
{
    public static async Task<List<Tarife>> OkuAsync(IConfiguration configuration)
    {
        var tarifeler = new List<Tarife>();
        await using var connection = new SqlConnection(configuration.GetConnectionString("Otopark"));
        await connection.OpenAsync();
        await using var command = new SqlCommand(
            "SELECT YerTuru, Saatlik, Haftalik, Aylik FROM dbo.Tarife ORDER BY Saatlik", connection);
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
            tarifeler.Add(new(reader.GetString(0), reader.GetInt32(1), reader.GetInt32(2), reader.GetInt32(3)));
        return tarifeler;
    }

    public static string Para(long tutar) =>
        tutar.ToString("N0", CultureInfo.GetCultureInfo("tr-TR")) + " TL";
}

public static partial class Plakalar
{
    [GeneratedRegex(@"^(0[1-9]|[1-7][0-9]|8[01])([A-Z]{1,3})([0-9]{2,5})$")]
    private static partial Regex PlakaDeseni();

    public static string Temizle(string? deger) =>
        string.Concat((deger ?? "").Where(c => !char.IsWhiteSpace(c)))
            .Replace('ı', 'I').Replace('İ', 'I').ToUpperInvariant();

    public static bool Gecerli(string plaka)
    {
        var match = PlakaDeseni().Match(plaka);
        return match.Success && plaka.Length is >= 7 and <= 8;
    }

    public static string Goster(string plaka) =>
        PlakaDeseni().Replace(plaka, "$1 $2 $3");
}
