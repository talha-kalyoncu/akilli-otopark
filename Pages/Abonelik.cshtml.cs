using System.Data;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Data.SqlClient;

namespace AkilliOtopark.Pages;

public class AbonelikModel(IConfiguration configuration) : PageModel
{
    public List<Tarife> Tarifeler { get; private set; } = [];
    public async Task OnGetAsync() => Tarifeler = await Tarife.OkuAsync(configuration);

    [BindProperty, Required(ErrorMessage = "Telefon numarası gir.")]
    [RegularExpression(@"5[0-9]{2} ?[0-9]{3} ?[0-9]{2} ?[0-9]{2}", ErrorMessage = "Telefonu 555 123 45 67 biçiminde gir.")]
    public string Telefon { get; set; } = "";

    [BindProperty, Required(ErrorMessage = "Ad soyad gir.")]
    [StringLength(100, ErrorMessage = "Ad soyad en fazla 100 karakter olabilir.")]
    public string MusteriAdi { get; set; } = "";

    [BindProperty, Required(ErrorMessage = "Plaka gir.")]
    [StringLength(20, ErrorMessage = "Plaka çok uzun.")]
    public string Plaka { get; set; } = "";

    [BindProperty]
    public string Plan { get; set; } = "Haftalık";

    [BindProperty]
    public string YerTuru { get; set; } = "Standart";

    [TempData]
    public string? Sonuc { get; set; }

    public async Task<IActionResult> OnPostAsync()
    {
        Tarifeler = await Tarife.OkuAsync(configuration);
        var plaka = Plakalar.Temizle(Plaka);
        if (!Plakalar.Gecerli(plaka))
            ModelState.AddModelError(nameof(Plaka), "Plakayı 41 ABC 123 biçiminde gir.");

        if (Plan is not ("Haftalık" or "Aylık"))
            ModelState.AddModelError(nameof(Plan), "Haftalık veya aylık planı seç.");

        if (YerTuru is not ("Standart" or "Sarjli"))
            ModelState.AddModelError(nameof(YerTuru), "Geçerli bir park türü seç.");

        if (!ModelState.IsValid)
            return Page();

        await using var connection = new SqlConnection(
            configuration.GetConnectionString("Otopark")
            ?? throw new InvalidOperationException("Otopark bağlantı ayarı bulunamadı."));
        await connection.OpenAsync();

        await using var command = new SqlCommand("dbo.AbonelikOlustur", connection);
        command.CommandType = CommandType.StoredProcedure;
        command.Parameters.Add("@MusteriAdi", SqlDbType.NVarChar, 100).Value = MusteriAdi.Trim();
        command.Parameters.Add("@Plaka", SqlDbType.VarChar, 12).Value = plaka;
        command.Parameters.Add("@Telefon", SqlDbType.VarChar, 10).Value = Telefon.Replace(" ", "");
        command.Parameters.Add("@Plan", SqlDbType.NVarChar, 10).Value = Plan;

        command.Parameters.Add("@YerTuru", SqlDbType.VarChar, 10).Value = YerTuru;

        try
        {
            await using var reader = await command.ExecuteReaderAsync();
            if (!await reader.ReadAsync())
                throw new InvalidOperationException("Abonelik sonucu alınamadı.");

            var tur = YerTuru == "Sarjli" ? "Şarjlı" : "Standart";
            Sonuc = $"{Plakalar.Goster(plaka)} için {reader.GetInt32(0)} numaralı yer ayrıldı ({tur}). "
                 + $"Geçerli günler: {reader.GetDateTime(1):dd.MM.yyyy} – {reader.GetDateTime(2):dd.MM.yyyy}. Abonelik bedeli {Tarife.Para(reader.GetInt32(3))}.";
            return RedirectToPage();
        }
        catch (SqlException ex) when (ex.Number is >= 50010 and <= 50015)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            return Page();
        }
    }
}
