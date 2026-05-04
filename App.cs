using Plugin.Maui.OCR;
using System.Diagnostics;
using System.Text.RegularExpressions;

namespace TextLiveIOSPOC;

public class App : Application
{
    public App()
    {
    }

    protected override Window CreateWindow(IActivationState? activationState)
    {
        return new Window(new NavigationPage(new MainPage()));
    }

    protected override async void OnStart()
    {
        base.OnStart();

        var args = Environment.GetCommandLineArgs();
        if (args.Length > 1)
        {
            string imagePath = args[^1];
            if (File.Exists(imagePath))
            {
                await RunOcrOnPath(imagePath);
            }
        }
    }

    private async Task RunOcrOnPath(string path)
    {
        try
        {
            using var stream = File.OpenRead(path);
            using var ms = new MemoryStream();
            await stream.CopyToAsync(ms);
            var result = await OcrPlugin.Default.RecognizeTextAsync(ms.ToArray());

            if (result.Success)
            {
                string text = result.AllText;
                Console.WriteLine("--- SMART DEVICE SCAN ---");
                
                // Use patterns to find data even if labels are missing
                string modelName = Regex.Match(text, @"iPhone\s*\d+\s*[A-Za-z\s]*").Value;
                string modelNumber = Regex.Match(text, @"[A-Z0-9]{5,9}/[A-Z]").Value;
                string serialNumber = Regex.Match(text, @"[A-Z0-9]{10,12}").Value;
                string iosVersion = Regex.Match(text, @"\d+\.\d+(\.\d+)?").Value;

                Console.WriteLine($"Model:  {modelName}");
                Console.WriteLine($"iOS:    {iosVersion}");
                Console.WriteLine($"Model#: {modelNumber}");
                Console.WriteLine($"Serial: {serialNumber}");
                Console.WriteLine("--------------------------");
                Console.WriteLine($"Raw Text: {text}");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error: {ex.Message}");
        }
    }
}
