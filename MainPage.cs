using Plugin.Maui.OCR;
using System.Text.RegularExpressions;

namespace TextLiveIOSPOC;

public class MainPage : ContentPage
{
    private Label _resultLabel;
    private Label _structuredInfoLabel;

    public MainPage()
    {
        Title = "iPhone Info Extractor";

        var button = new Button
        {
            Text = "Scan iPhone Info Screen",
            Margin = 20,
            HorizontalOptions = LayoutOptions.Center
        };
        button.Clicked += OnPickImageClicked;

        _structuredInfoLabel = new Label
        {
            Text = "Scan an image to extract device details.",
            FontAttributes = FontAttributes.Bold,
            TextColor = Colors.DeepSkyBlue,
            Margin = 20
        };

        _resultLabel = new Label
        {
            Text = "Raw text will appear here.",
            Margin = 20,
            FontSize = 12,
            TextColor = Colors.Gray
        };

        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Children = { button, _structuredInfoLabel, new BoxView { HeightRequest = 1, Color = Colors.LightGray }, _resultLabel }
            }
        };
    }

    private async void OnPickImageClicked(object? sender, EventArgs e)
    {
        try
        {
            var result = await FilePicker.Default.PickAsync(new PickOptions
            {
                PickerTitle = "Please select the iPhone info screenshot",
                FileTypes = FilePickerFileType.Images
            });

            if (result != null)
            {
                _structuredInfoLabel.Text = "Analyzing Image...";
                
                using var stream = await result.OpenReadAsync();
                using var ms = new MemoryStream();
                await stream.CopyToAsync(ms);
                
                // We specify Korean ("ko") just in case the language pack is installed
                var ocrResult = await OcrPlugin.Default.RecognizeTextAsync(ms.ToArray());

                if (ocrResult.Success)
                {
                    _resultLabel.Text = $"Full Scan:\n{ocrResult.AllText}";
                    ParseIPhoneInfoSmart(ocrResult.AllText);
                }
                else
                {
                    _structuredInfoLabel.Text = "OCR failed to recognize text.";
                }
            }
        }
        catch (Exception ex)
        {
            _structuredInfoLabel.Text = $"Error: {ex.Message}";
        }
    }

    private void ParseIPhoneInfoSmart(string text)
    {
        // 1. Try Label-based extraction (Korean)
        string? modelName = ExtractValue(text, "모델명");
        string? modelNumber = ExtractValue(text, "모델 번호");
        string? serialNumber = ExtractValue(text, "일련 번호");
        string? iosVersion = ExtractValue(text, "iOS 버전");

        // 2. Fallback to Smart Pattern-based extraction
        
        // Find all "iPhone" occurrences and pick the one that looks like a real model (e.g. contains Pro, Max, or a known number)
        var modelMatches = Regex.Matches(text, @"iPhone\s*(1[1-6]\s*(Pro|Max|Plus|mini)*|[\d\s]+(Pro|Max|Plus|mini)+)", RegexOptions.IgnoreCase);
        if (string.IsNullOrEmpty(modelName) && modelMatches.Count > 0)
        {
            // Pick the longest/most descriptive match
            modelName = modelMatches.Cast<Match>().OrderByDescending(m => m.Value.Length).First().Value;
        }

        // If still nothing, just look for any iPhone + Number
        if (string.IsNullOrEmpty(modelName))
            modelName = Regex.Match(text, @"iPhone\s*\d+").Value;

        // Model Number (e.g. MU783KH/A)
        if (string.IsNullOrEmpty(modelNumber))
            modelNumber = Regex.Match(text, @"[A-Z0-9]{5,9}/[A-Z]").Value;

        // Serial Number (10-12 alphanumeric)
        if (string.IsNullOrEmpty(serialNumber))
            serialNumber = Regex.Match(text, @"[A-Z0-9]{10,12}").Value;

        // iOS Version (look for a number after 'iOS' or just a version-like string that isn't the model)
        if (string.IsNullOrEmpty(iosVersion))
        {
            var versionMatch = Regex.Match(text, @"(?:iOS\s*)(\d+\.\d+(\.\d+)?)", RegexOptions.IgnoreCase);
            if (versionMatch.Success)
                iosVersion = versionMatch.Groups[1].Value;
            else
                iosVersion = Regex.Match(text, @"\b\d{1,2}\.\d+(\.\d+)?\b").Value;
        }

        var summary = "--- DEVICE SUMMARY ---\n";
        summary += $"Model Name: {modelName ?? "Not Found"}\n";
        summary += $"iOS Version: {iosVersion ?? "Not Found"}\n";
        summary += $"Model Number: {modelNumber ?? "Not Found"}\n";
        summary += $"Serial Number: {serialNumber ?? "Not Found"}\n";

        _structuredInfoLabel.Text = summary;
    }

    private string? ExtractValue(string text, string label)
    {
        var pattern = $@"{label}\s*[:>]*\s*([^\n\r]+)";
        var match = Regex.Match(text, pattern, RegexOptions.IgnoreCase);
        if (match.Success)
            return match.Groups[1].Value.Trim().Replace(">", "").Trim();
        return null;
    }
}
