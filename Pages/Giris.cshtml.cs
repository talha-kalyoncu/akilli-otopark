using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;

namespace AkilliOtopark.Pages;

[EnableRateLimiting("GorevliGirisi")]
public class GirisModel(IConfiguration configuration) : PageModel
{
    [BindProperty]
    public string? KullaniciAdi { get; set; }

    [BindProperty]
    public string? Parola { get; set; }

    public IActionResult OnGet() =>
        User.Identity?.IsAuthenticated == true ? RedirectToPage("/Gorevli") : Page();

    public async Task<IActionResult> OnPostAsync()
    {
        var ayarliParola = configuration["Gorevli:Parola"];
        if (string.IsNullOrWhiteSpace(ayarliParola))
        {
            ModelState.AddModelError("", "Görevli hesabı henüz yapılandırılmadı.");
            return Page();
        }

        if (KullaniciAdi != "gorevli" || Parola is null || Parola.Length > 128 ||
            !CryptographicOperations.FixedTimeEquals(
                SHA256.HashData(Encoding.UTF8.GetBytes(Parola)),
                SHA256.HashData(Encoding.UTF8.GetBytes(ayarliParola))))
        {
            ModelState.AddModelError("", "Kullanıcı adı veya parola hatalı.");
            return Page();
        }

        var identity = new ClaimsIdentity(
            [new Claim(ClaimTypes.Name, "gorevli")],
            CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(new ClaimsPrincipal(identity));
        return RedirectToPage("/Gorevli");
    }
}
