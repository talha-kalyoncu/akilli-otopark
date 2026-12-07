using Microsoft.AspNetCore.Mvc.RazorPages;

namespace AkilliOtopark.Pages;

public class IndexModel(IConfiguration configuration) : PageModel
{
    public List<Tarife> Tarifeler { get; private set; } = [];
    public async Task OnGetAsync() => Tarifeler = await Tarife.OkuAsync(configuration);
}
