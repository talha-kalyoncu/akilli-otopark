using System.Diagnostics;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;

const int istekSayisi = 100;
const int tekrarSayisi = 3;
int[] istemciSayilari = [1, 5, 10];

using var istemci = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
{
    BaseAddress = new Uri("http://127.0.0.1:8080"),
    Timeout = TimeSpan.FromSeconds(10)
};

try
{
    await GorevliGirisi(istemci, args.Length == 0 ? "appsettings.json" : args[0]);

    // ilk istekleri ölçüme katmadan paneli ısıt
    for (var i = 0; i < 5; i++)
    {
        if ((await PaneliOlc(istemci)) is null)
            throw new InvalidOperationException("Görevli paneli ön kontrolde HTTP 200 vermedi.");
    }

    await using var csv = new StreamWriter("deney-sonuclari.csv");
    await csv.WriteLineAsync("istemci,tekrar,istek,basarili,hata,hata_yuzdesi,ortalama_ms,p95_ms,baslangic_utc,bitis_utc");
    foreach (var istemciSayisi in istemciSayilari)
    {
        for (var tekrar = 1; tekrar <= tekrarSayisi; tekrar++)
        {
            var baslangic = DateTimeOffset.UtcNow;
            var isler = Enumerable.Range(0, istemciSayisi)
                .Select(sira => IstekGonder(istemci, sira, istemciSayisi, istekSayisi));
            var sureler = (await Task.WhenAll(isler)).SelectMany(sure => sure).Order().ToArray();
            var bitis = DateTimeOffset.UtcNow;

            // p95 için sıralı listenin yüzde 95 sırasını seç
            var hata = istekSayisi - sureler.Length;
            var ortalama = sureler.Length > 0 ? sureler.Average() : (double?)null;
            var p95 = sureler.Length > 0 ? sureler[(int)Math.Ceiling(sureler.Length * 0.95) - 1] : (double?)null;
            var hataYuzdesi = 100.0 * hata / istekSayisi;
            await csv.WriteLineAsync(FormattableString.Invariant(
                $"{istemciSayisi},{tekrar},{istekSayisi},{sureler.Length},{hata},{hataYuzdesi:F2},{ortalama:F2},{p95:F2},{baslangic:O},{bitis:O}"));
            await csv.FlushAsync();
            var sonuc = $"ortalama {ortalama:F2} ms | p95 {p95:F2} ms";
            Console.WriteLine($"{istemciSayisi,2} istemci | tekrar {tekrar} | {hata} hata | " +
                (ortalama.HasValue ? sonuc : "başarılı yanıt yok"));
        }
    }
}
catch (Exception hata)
{
    Console.Error.WriteLine($"Deney tamamlanamadı. {hata.Message}");
    return 1;
}
return 0;

static async Task GorevliGirisi(HttpClient istemci, string ayarYolu)
{
    using var ayar = JsonDocument.Parse(await File.ReadAllTextAsync(ayarYolu));
    var parola = ayar.RootElement.GetProperty("Gorevli").GetProperty("Parola").GetString();
    var sayfa = await istemci.GetStringAsync("/Giris");

    // formdaki güvenlik değerini giriş isteğine ekle
    var alan = Regex.Match(sayfa,
        """<input\b[^>]*\bname="__RequestVerificationToken"[^>]*>""", RegexOptions.IgnoreCase);
    var deger = Regex.Match(alan.Value, @"\bvalue=""([^""]+)""", RegexOptions.IgnoreCase);
    if (string.IsNullOrWhiteSpace(parola) || !deger.Success)
        throw new InvalidOperationException("Görevli parolası veya giriş formu okunamadı.");

    using var form = new FormUrlEncodedContent(new Dictionary<string, string>
    {
        ["KullaniciAdi"] = "gorevli",
        ["Parola"] = parola,
        ["__RequestVerificationToken"] = WebUtility.HtmlDecode(deger.Groups[1].Value)
    });
    using var yanit = await istemci.PostAsync("/Giris", form);
    if (yanit.StatusCode != HttpStatusCode.Found || yanit.Headers.Location?.OriginalString != "/Gorevli")
        throw new InvalidOperationException("Görevli girişi başarısız oldu.");
}

static async Task<List<double>> IstekGonder(HttpClient istemci, int sira, int aralik, int toplam)
{
    var sureler = new List<double>();
    for (var i = sira; i < toplam; i += aralik)
    {
        var sure = await PaneliOlc(istemci);
        if (sure.HasValue)
            sureler.Add(sure.Value);

        await Task.Delay(200);
    }
    return sureler;
}

static async Task<double?> PaneliOlc(HttpClient istemci)
{
    var kronometre = Stopwatch.StartNew();
    try
    {
        using var yanit = await istemci.GetAsync("/Gorevli");
        return yanit.StatusCode == HttpStatusCode.OK ? kronometre.Elapsed.TotalMilliseconds : null;
    }
    catch (HttpRequestException)
    {
        return null;
    }
    catch (OperationCanceledException)
    {
        return null;
    }
}
