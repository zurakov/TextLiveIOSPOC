using Plugin.Maui.OCR;
using System.Text.RegularExpressions;

namespace TextLiveIOSPOC;

public class App : Application
{
    public App() { }

    protected override Window CreateWindow(IActivationState? activationState)
        => new Window(new NavigationPage(new MainPage()));

    protected override async void OnStart()
    {
        base.OnStart();
        var args = Environment.GetCommandLineArgs();
        if (args.Length > 1)
        {
            string imagePath = args[^1];
            if (File.Exists(imagePath))
                await RunOcrOnPath(imagePath);
        }
    }

    private static async Task RunOcrOnPath(string path)
    {
        try
        {
            using var stream = File.OpenRead(path);
            using var ms = new MemoryStream();
            await stream.CopyToAsync(ms);
            var bytes = ms.ToArray();

            OcrResult result;
            try
            {
                var options = new OcrOptions.Builder().SetLanguage("ko").Build();
                result = await OcrPlugin.Default.RecognizeTextAsync(bytes, options);
            }
            catch
            {
                result = await OcrPlugin.Default.RecognizeTextAsync(bytes);
            }

            if (!result.Success) return;

            string text = result.AllText;
            Console.WriteLine("--- SMART DEVICE SCAN ---");

            string modelName = Regex.Match(text, @"iPhone\s*\d+\s*(Pro\s*(Max)?|Plus|mini)?", RegexOptions.IgnoreCase).Value.Trim();
            string modelNumber = Regex.Match(text, @"[A-Z]{2,3}\d{2,3}[A-Z]{2}/[A-Z]").Value;
            string serialNumber = Regex.Match(text, @"\b[A-Z0-9]{10,12}\b").Value;
            string iosVersion = Regex.Match(text, @"(\d{1,2}\.\d+(?:\.\d+)?)").Groups[1].Value;

            // IMEI: 15 contiguous digits (possibly spaced)
            var imeiMatches = Regex.Matches(text, @"\b(\d[\d\s]{12,17}\d)\b");
            var imeis = imeiMatches.Cast<Match>()
                .Select(m => Regex.Replace(m.Value, @"\s+", ""))
                .Where(s => s.Length == 15)
                .ToList();

            Console.WriteLine($"Model:   {modelName}");
            Console.WriteLine($"iOS:     {iosVersion}");
            Console.WriteLine($"Model#:  {modelNumber}");
            Console.WriteLine($"Serial:  {serialNumber}");
            Console.WriteLine($"IMEI:    {(imeis.Count > 0 ? imeis[0] : "N/A")}");
            Console.WriteLine($"IMEI2:   {(imeis.Count > 1 ? imeis[1] : "N/A")}");
            Console.WriteLine("--------------------------");
            Console.WriteLine($"Raw Text:\n{text}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error: {ex.Message}");
        }
    }
}