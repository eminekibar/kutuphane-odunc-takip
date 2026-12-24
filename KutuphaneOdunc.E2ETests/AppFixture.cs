using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Microsoft.Playwright;

namespace KutuphaneOdunc.E2ETests;

// Bütün uçtan uca testler için bir kez çalışır:
// 1. Uygulamayı geçici bir klasöre publish eder.
// 2. Publish çıktısını ayrı bir süreç olarak, boş bir portta ve boş bir veritabanıyla başlatır.
//    Örnek veri yüklenince veritabanı dosyası şablon olarak saklanır. Her test sınıfı bu şablonun
//    bir kopyasıyla başlar (VeritabaniniSifirlaAsync); sınıflar birbirinin kayıtlarını görmez.
// 3. Playwright'ın Chromium tarayıcısını kurar ve başlatır.
public sealed class AppFixture : IAsyncLifetime
{
    private static readonly TimeSpan StartupTimeout = TimeSpan.FromSeconds(60);

    private Process? _app;
    private int _port;
    private IPlaywright? _playwright;
    private string _publishDir = "";
    private readonly StringBuilder _appOutput = new();

    public string BaseUrl { get; private set; } = "";
    public IBrowser Browser { get; private set; } = default!;

    public async Task InitializeAsync()
    {
        Assertions.SetDefaultExpectTimeout(15_000);

        var root = FindRepositoryRoot();
        _publishDir = Path.Combine(Path.GetTempPath(), "kutuphane-e2e-" + Guid.NewGuid().ToString("N"));
        var project = Path.Combine(root, "KutuphaneOdunc", "KutuphaneOdunc.csproj");
        await RunAsync("dotnet", $"publish \"{project}\" -c Release -o \"{_publishDir}\"", root);

        _port = GetFreePort();
        await StartAppAsync();

        // İlk açılışta migration'lar uygulandı ve örnek veri yüklendi; uygulama kapatılıp dosya şablon olarak saklanır.
        await StopAppAsync();
        CopyDatabase(DatabasePath, TemplatePath);
        await StartAppAsync();

        // İlk çalıştırmada Chromium'u indirir (yaklaşık 150 MB), sonraki çalıştırmalarda hiçbir şey yapmaz.
        var exitCode = Microsoft.Playwright.Program.Main(new[] { "install", "chromium" });
        if (exitCode != 0)
            throw new InvalidOperationException("Playwright Chromium kurulamadı.");

        _playwright = await Playwright.CreateAsync();

        // HEADED=1 ortam değişkeniyle tarayıcı görünür ve yavaş çalışır (testleri izlemek için).
        var headed = Environment.GetEnvironmentVariable("HEADED") == "1";
        Browser = await _playwright.Chromium.LaunchAsync(new()
        {
            Headless = !headed,
            SlowMo = headed ? 300 : 0
        });
    }

    public async Task DisposeAsync()
    {
        if (Browser is not null)
            await Browser.CloseAsync();
        _playwright?.Dispose();

        await StopAppAsync();

        try { Directory.Delete(_publishDir, recursive: true); } catch { /* geçici klasör, silinemezse sorun değil */ }
    }

    private string DatabasePath => Path.Combine(_publishDir, "e2e.db");
    private string TemplatePath => Path.Combine(_publishDir, "e2e-sablon.db");

    // Uygulamayı durdurur, veritabanını örnek verinin yüklendiği haline döndürür ve aynı adreste yeniden başlatır.
    // Oturum çerezleri geçerli kalır: kullanıcılar şablonda aynı kimlikle duruyor, adres de değişmiyor.
    public async Task VeritabaniniSifirlaAsync()
    {
        await StopAppAsync();
        CopyDatabase(TemplatePath, DatabasePath);
        await StartAppAsync();
    }

    // Uygulamayı aynı veritabanıyla yeniden başlatır (kayıtların kalıcı olduğunu denemek için).
    public async Task YenidenBaslatAsync()
    {
        await StopAppAsync();
        await StartAppAsync();
    }

    private async Task StopAppAsync()
    {
        if (_app is null)
            return;

        if (!_app.HasExited)
        {
            _app.Kill(entireProcessTree: true);
            await _app.WaitForExitAsync();
        }
        _app.Dispose();
        _app = null;
    }

    // SQLite veritabanı ana dosya ve varsa -wal / -shm dosyalarından oluşur; hepsi birlikte kopyalanır.
    private static void CopyDatabase(string from, string to)
    {
        foreach (var suffix in new[] { "", "-wal", "-shm" })
        {
            File.Delete(to + suffix);
            if (File.Exists(from + suffix))
                File.Copy(from + suffix, to + suffix);
        }
    }

    private async Task StartAppAsync()
    {
        BaseUrl = $"http://127.0.0.1:{_port}";

        var info = new ProcessStartInfo("dotnet", "KutuphaneOdunc.dll")
        {
            // Uygulama wwwroot klasörünü çalıştığı klasöre göre bulur.
            WorkingDirectory = _publishDir,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false
        };
        info.Environment["ASPNETCORE_URLS"] = BaseUrl;
        info.Environment["ASPNETCORE_ENVIRONMENT"] = "Production";
        // Her test çalıştırması kendi boş veritabanıyla başlar; geliştirme veritabanına dokunulmaz.
        info.Environment["ConnectionStrings__DefaultConnection"] = $"Data Source={DatabasePath}";

        _app = Process.Start(info) ?? throw new InvalidOperationException("Uygulama başlatılamadı.");
        _app.OutputDataReceived += (_, e) => { if (e.Data is not null) lock (_appOutput) _appOutput.AppendLine(e.Data); };
        _app.ErrorDataReceived += (_, e) => { if (e.Data is not null) lock (_appOutput) _appOutput.AppendLine(e.Data); };
        _app.BeginOutputReadLine();
        _app.BeginErrorReadLine();

        await WaitUntilReadyAsync();
    }

    // Uygulama istek kabul edene kadar bekler. Süreç erken kapanırsa çıktısıyla birlikte hata verir.
    private async Task WaitUntilReadyAsync()
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
        var deadline = DateTime.UtcNow + StartupTimeout;

        while (DateTime.UtcNow < deadline)
        {
            if (_app!.HasExited)
                throw new InvalidOperationException($"Uygulama başlarken kapandı (çıkış kodu {_app.ExitCode}):\n{AppOutput}");

            try
            {
                using var response = await http.GetAsync(BaseUrl + "/books");
                if (response.IsSuccessStatusCode)
                    return;
            }
            catch (HttpRequestException) { /* henüz dinlemiyor */ }
            catch (TaskCanceledException) { /* istek zaman aşımına uğradı */ }

            await Task.Delay(250);
        }

        throw new TimeoutException($"Uygulama {StartupTimeout.TotalSeconds} saniyede açılmadı:\n{AppOutput}");
    }

    private string AppOutput
    {
        get { lock (_appOutput) return _appOutput.ToString(); }
    }

    private static int GetFreePort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    private static string FindRepositoryRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "KutuphaneOdunc.sln")))
            dir = dir.Parent;

        return dir?.FullName ?? throw new DirectoryNotFoundException("KutuphaneOdunc.sln bulunamadı.");
    }

    private static async Task RunAsync(string fileName, string arguments, string workingDirectory)
    {
        var info = new ProcessStartInfo(fileName, arguments)
        {
            WorkingDirectory = workingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        using var process = Process.Start(info)!;
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();

        if (process.ExitCode != 0)
            throw new InvalidOperationException($"'{fileName} {arguments}' başarısız oldu:\n{await output}\n{await error}");
    }
}

[CollectionDefinition(Name)]
public class AppCollection : ICollectionFixture<AppFixture>
{
    public const string Name = "Uygulama";
}
