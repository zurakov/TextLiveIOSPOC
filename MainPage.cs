using System.Text.RegularExpressions;
using CommunityToolkit.Maui.Storage;
using Plugin.Maui.OCR;

namespace TextLiveIOSPOC;

public class MainPage : ContentPage
{
    // ── iPhone model name list (longest/most-specific first) ─────────
    private static readonly string[] IPhoneModels =
    [
        "iPhone 16 Pro Max","iPhone 16 Pro","iPhone 16 Plus","iPhone 16",
        "iPhone 15 Pro Max","iPhone 15 Pro","iPhone 15 Plus","iPhone 15",
        "iPhone 14 Pro Max","iPhone 14 Pro","iPhone 14 Plus","iPhone 14",
        "iPhone 13 Pro Max","iPhone 13 Pro","iPhone 13 mini","iPhone 13",
        "iPhone 12 Pro Max","iPhone 12 Pro","iPhone 12 mini","iPhone 12",
        "iPhone 11 Pro Max","iPhone 11 Pro","iPhone 11",
        "iPhone XS Max","iPhone XS","iPhone XR","iPhone X",
        "iPhone SE (3rd generation)","iPhone SE (2nd generation)","iPhone SE",
        "iPhone 8 Plus","iPhone 8","iPhone 7 Plus","iPhone 7",
        "iPhone 6s Plus","iPhone 6s","iPhone 6 Plus","iPhone 6"
    ];

    // Known IMEI TAC leading digits
    private static readonly string[] ImeiPrefixes =
        ["35", "86", "01", "49", "45", "52", "99"];

    // ── UI fields ────────────────────────────────────────────────────
    private readonly FileResult?[] _slots = new FileResult?[3];
    private readonly Label[] _statusLabels = new Label[3];
    private readonly string[] _slotNames = { "1. IMEI Screen", "2. Info Screen", "3. Legal Screen" };
    private readonly Button _runBtn;

    private readonly Label _lbName = new() { Text = "—", FontSize = 15 };
    private readonly Label _lbModel = new() { Text = "—", FontSize = 15 };
    private readonly Label _lbImei1 = new() { Text = "—", FontSize = 15, FontFamily = "Courier" };
    private readonly Label _lbImei2 = new() { Text = "—", FontSize = 15, FontFamily = "Courier" };
    private readonly Editor _rawEditor = new() { IsReadOnly = true, HeightRequest = 200, FontSize = 12 };

    // ── Constructor ──────────────────────────────────────────────────
    public MainPage()
    {
        Padding = 20;
        Title = "iPhone Info Extractor";

        var stack = new VerticalStackLayout { Spacing = 14 };

        // Section: photo pickers
        stack.Children.Add(MakeHeader("📷 Select Photos"));

        for (int i = 0; i < 3; i++)
        {
            int idx = i;
            var row = new HorizontalStackLayout { Spacing = 10 };

            var btn = new Button
            {
                Text = $"Pick {_slotNames[i]}",
                WidthRequest = 175,
                HeightRequest = 40
            };
            btn.Clicked += async (_, _) => await PickFile(idx);

            _statusLabels[i] = new Label
            {
                Text = "No file",
                TextColor = Colors.Gray,
                VerticalOptions = LayoutOptions.Center,
                FontSize = 13
            };

            row.Children.Add(btn);
            row.Children.Add(_statusLabels[i]);
            stack.Children.Add(row);
        }

        // Run button
        _runBtn = new Button
        {
            Text = "▶  RUN OCR",
            IsEnabled = false,
            HeightRequest = 52,
            BackgroundColor = Color.FromArgb("#1A3A6B"),
            TextColor = Colors.White,
            FontAttributes = FontAttributes.Bold,
            FontSize = 16
        };
        _runBtn.Clicked += OnRunOcr;
        stack.Children.Add(_runBtn);

        var bulkBtn = new Button
        {
            Text = "📂 Bulk Process Folder",
            HeightRequest = 52,
            BackgroundColor = Colors.DarkOrange,
            TextColor = Colors.White,
            FontAttributes = FontAttributes.Bold,
            FontSize = 16,
            Margin = new Thickness(0, 4)
        };
        bulkBtn.Clicked += OnBulkProcessFolder;
        stack.Children.Add(bulkBtn);

        // Section: results
        stack.Children.Add(new BoxView { HeightRequest = 1, Color = Colors.LightGray, Margin = new Thickness(0, 4) });
        stack.Children.Add(MakeHeader("📋 Extracted Info"));

        stack.Children.Add(MakeResultRow("iPhone name", _lbName));
        stack.Children.Add(MakeResultRow("Model number", _lbModel));
        stack.Children.Add(MakeResultRow("IMEI 1", _lbImei1));
        stack.Children.Add(MakeResultRow("IMEI 2", _lbImei2));

        stack.Children.Add(new BoxView { HeightRequest = 1, Color = Colors.LightGray, Margin = new Thickness(0, 4) });
        stack.Children.Add(MakeHeader("📄 Raw OCR Text"));
        stack.Children.Add(new Border { Content = _rawEditor, Stroke = Colors.Gray, Padding = 5, Margin = new Thickness(0, 5) });

        Content = new ScrollView { Content = stack };
    }

    // ── Helper: section header ───────────────────────────────────────
    private static Label MakeHeader(string text) => new()
    {
        Text = text,
        FontAttributes = FontAttributes.Bold,
        FontSize = 17,
        Margin = new Thickness(0, 4, 0, 0)
    };

    // ── Helper: labelled result row ──────────────────────────────────
    private static Grid MakeResultRow(string key, Label valueLabel)
    {
        var g = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(new GridLength(115)),
                new ColumnDefinition(GridLength.Star)
            },
            Margin = new Thickness(0, 3)
        };
        var keyLabel = new Label
        {
            Text = key,
            TextColor = Colors.Gray,
            FontSize = 14,
            VerticalOptions = LayoutOptions.Center
        };
        Grid.SetColumn(valueLabel, 1);
        g.Children.Add(keyLabel);
        g.Children.Add(valueLabel);
        return g;
    }

    // ── File picker ──────────────────────────────────────────────────
    private async Task PickFile(int idx)
    {
        try
        {
            var result = await FilePicker.Default.PickAsync(
                new PickOptions { FileTypes = FilePickerFileType.Images });

            if (result is null) return;

            _slots[idx] = result;
            _statusLabels[idx].Text = "✓ " + result.FileName;
            _statusLabels[idx].TextColor = Colors.Green;
            _runBtn.IsEnabled = _slots.Any(s => s != null);
        }
        catch (Exception ex)
        {
            await DisplayAlert("Error", ex.Message, "OK");
        }
    }

    // ── OCR runner ───────────────────────────────────────────────────
    private async void OnRunOcr(object? sender, EventArgs e)
    {
        _runBtn.IsEnabled = false;
        _runBtn.Text = "Processing…";

        // Reset result labels
        _lbName.Text = _lbModel.Text = _lbImei1.Text = _lbImei2.Text = "Reading…";
        _rawEditor.Text = "";

        try
        {
            await OcrPlugin.Default.InitAsync();

            // Use Korean language setting — your screens are in Korean
            var options = new OcrOptions.Builder().SetLanguage("ko").Build();

            var allText = new System.Text.StringBuilder();

            for (int i = 0; i < 3; i++)
            {
                if (_slots[i] is null) continue;

                using var stream = await _slots[i]!.OpenReadAsync();
                using var ms = new MemoryStream();
                await stream.CopyToAsync(ms);

                var ocrResult = await OcrPlugin.Default.RecognizeTextAsync(ms.ToArray(), options);
                if (ocrResult.Success)
                    allText.AppendLine(ocrResult.AllText);
            }

            var combined = allText.ToString();
            _rawEditor.Text = combined; // Show the pure text as requested
            
            var imeis = FindImeis(combined);

            _lbName.Text = FindIPhoneName(combined) ?? "Not found";
            _lbModel.Text = FindModel(combined) ?? "Not found";
            _lbImei1.Text = imeis.Count > 0 ? imeis[0] : "Not found";
            _lbImei2.Text = imeis.Count > 1 ? imeis[1] : "Not found";
        }
        catch (Exception ex)
        {
            await DisplayAlert("OCR Error", ex.Message, "OK");
            _lbName.Text = _lbModel.Text = _lbImei1.Text = _lbImei2.Text = "Error";
        }
        finally
        {
            _runBtn.IsEnabled = true;
            _runBtn.Text = "▶  RUN OCR";
        }
    }

    // ── Bulk Folder Processing ───────────────────────────────────────
    private async void OnBulkProcessFolder(object? sender, EventArgs e)
    {
        try
        {
            var result = await FolderPicker.Default.PickAsync();
            if (result is null || !result.IsSuccessful) return;

            string folderPath = result.Folder.Path;
            var files = Directory.GetFiles(folderPath, "*.*")
                .Where(f => Regex.IsMatch(f, @"\.(jpg|jpeg|png)$", RegexOptions.IgnoreCase))
                .OrderBy(f =>
                {
                    // Sort by the number in "image_123.jpg"
                    var m = Regex.Match(Path.GetFileName(f), @"\d+");
                    return m.Success ? int.Parse(m.Value) : int.MaxValue;
                })
                .ToList();

            if (files.Count < 3)
            {
                await DisplayAlert("Oops", "Not enough images in folder (need sets of 3).", "OK");
                return;
            }

            int sets = files.Count / 3;
            var devices = new List<object>();

            await OcrPlugin.Default.InitAsync();
            var options = new OcrOptions.Builder().SetLanguage("ko").Build();

            // Define the filename ONCE at the start so it doesn't change during the run
            string outDir = @"C:\Users\Zafar\Desktop\TextLiveIOSPOC\jsonoutput";
            if (!Directory.Exists(outDir)) Directory.CreateDirectory(outDir);
            string masterFilePath = Path.Combine(outDir, $"bulk_results_{DateTime.Now:yyyyMMdd_HHmmss}.json");

            for (int i = 0; i < sets; i++)
            {
                var deviceData = new
                {
                    DeviceNo = i + 1,
                    ImeiPhoto = Path.GetFileName(files[i * 3]),
                    InfoPhoto = Path.GetFileName(files[i * 3 + 1]),
                    LegalPhoto = Path.GetFileName(files[i * 3 + 2]),
                    ExtractionTime = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                };

                var combinedText = new System.Text.StringBuilder();

                for (int j = 0; j < 3; j++)
                {
                    var bytes = await File.ReadAllBytesAsync(files[i * 3 + j]);
                    var ocr = await OcrPlugin.Default.RecognizeTextAsync(bytes, options);
                    if (ocr.Success) combinedText.AppendLine(ocr.AllText);
                }

                string text = combinedText.ToString();
                var imeis = FindImeis(text);

                var finalEntry = new
                {
                    deviceData.DeviceNo,
                    deviceData.ImeiPhoto,
                    deviceData.InfoPhoto,
                    deviceData.LegalPhoto,
                    deviceData.ExtractionTime,
                    ModelName = FindIPhoneName(text) ?? "Unknown",
                    ModelNumber = FindModel(text) ?? "Unknown",
                    Imei1 = imeis.Count > 0 ? imeis[0] : "Not found",
                    Imei2 = imeis.Count > 1 ? imeis[1] : "Not found",
                    RawText = text
                };

                devices.Add(finalEntry);

                // --- SAVE MASTER JSON INCREMENTALLY ---
                var masterJson = System.Text.Json.JsonSerializer.Serialize(devices, new System.Text.Json.JsonSerializerOptions { WriteIndented = true });
                await File.WriteAllTextAsync(masterFilePath, masterJson);
                
                // Update status for the user
                _lbName.Text = $"Processed {i+1}/{sets}...";
            }

            await DisplayAlert("Success", $"Finished! Check the bulk_all_devices_*.json file.", "OK");
        }
        catch (Exception ex)
        {
            await DisplayAlert("Bulk Error", ex.Message, "OK");
        }
    }

    // ════════════════════════════════════════════════════════════════
    //  EXTRACTION HELPERS
    // ════════════════════════════════════════════════════════════════

    /// <summary>
    /// Scan text for the longest matching iPhone model name.
    /// List is ordered longest-first so "iPhone 15 Pro Max" wins over "iPhone 15 Pro".
    /// </summary>
    private static string? FindIPhoneName(string text)
    {
        foreach (var model in IPhoneModels)
            if (text.Contains(model, StringComparison.OrdinalIgnoreCase))
                return model;
        return null;
    }

    /// <summary>
    /// Find Apple model number like MTUX3KH/A or MTUV3KH/A.
    /// Pattern: 1-4 uppercase letters, then alphanumeric body (must contain a digit), then /XX.
    /// </summary>
    private static string? FindModel(string text)
    {
        // Normalise: OCR sometimes inserts a space before the slash → "MTUX3KH /A" → fix
        var normalised = Regex.Replace(text, @"([A-Z0-9]{6,9})\s*/\s*([A-Z]{1,2})", "$1/$2");

        foreach (Match m in Regex.Matches(normalised, @"\b([A-Z]{1,4}[A-Z0-9]{3,8}[/\.][A-Z]{1,2})\b"))
        {
            var val = m.Groups[1].Value;
            // Must contain at least one digit (rules out plain words like "PRO/A")
            if (Regex.IsMatch(val, @"\d"))
                return val;
        }
        return null;
    }

    /// <summary>FindSerial
    /// Find all 15-digit IMEIs.
    /// 
    /// KEY INSIGHT: iPhone displays IMEIs with spaces in groups of 2-6-6-1
    ///   e.g.  "35 355480 121983 2"  →  "353554801219832"
    /// So we must collapse ALL spaces/dashes/dots before searching.
    /// 
    /// We run Luhn check first; if zero pass (OCR digit errors), fall back
    /// to prefix-only matching.
    /// </summary>
    private static List<string> FindImeis(string text)
    {
        var results = new List<string>();

        // Normalize OCR weirdness
        text = text
            .Replace("IME12", "IMEI2")
            .Replace("1MEI", "IMEI")
    .Replace("|MEI", "IMEI")
            .Replace("IME1Z", "IMEI2")
            .Replace("lMEI", "IMEI")
            .Replace("IMEl", "IMEI");

        // =========================================================
        // PATTERN 1:
        // Proper grouped IMEI:
        // 35 388419 239885 7
        // =========================================================
        var groupedPattern = @"(?<!\d)(\d{2})[\s\-\.]+(\d{6})[\s\-\.]+(\d{6})[\s\-\.]+(\d)(?!\d)";

        foreach (Match m in Regex.Matches(text, groupedPattern))
        {
            var candidate =
                m.Groups[1].Value +
                m.Groups[2].Value +
                m.Groups[3].Value +
                m.Groups[4].Value;

            AddIfValid(candidate, results);
        }

        // =========================================================
        // PATTERN 2:
        // Flat 15-digit IMEI
        // =========================================================
        foreach (Match m in Regex.Matches(text, @"(?<!\d)\d{15}(?!\d)"))
        {
            AddIfValid(m.Value, results);
        }

        // =========================================================
        // PATTERN 3:
        // OCR broken spacing:
        // IMEI2 35 388419 239885 7
        // IMEI2353884192398857
        // =========================================================
        var afterImeiPattern =
            @"IMEI\s*[12]?\s*[:#]?\s*((?:\d[\s\-\.]*){15,20})";

        foreach (Match m in Regex.Matches(
                     text,
                     afterImeiPattern,
                     RegexOptions.IgnoreCase))
        {
            var digits = Regex.Replace(m.Groups[1].Value, @"\D", "");

            if (digits.Length >= 15)
            {
                for (int i = 0; i <= digits.Length - 15; i++)
                {
                    var candidate = digits.Substring(i, 15);
                    AddIfValid(candidate, results);
                }
            }
        }

        // =========================================================
        // Remove duplicates
        // =========================================================
        results = results.Distinct().ToList();

        // Prefer Luhn-valid IMEIs
        var valid = results.Where(LuhnCheck).ToList();

        return valid.Count > 0 ? valid : results;
    }

    private static void AddIfValid(string candidate, List<string> results)
    {
        // Must be 15 digits
        if (candidate.Length != 15)
            return;

        // Must start with known TAC prefix
        if (!ImeiPrefixes.Any(p => candidate.StartsWith(p)))
            return;

        // Reject obvious garbage
        if (candidate.Distinct().Count() < 4)
            return;

        if (!results.Contains(candidate))
            results.Add(candidate);
    }

    /// <summary>Standard Luhn algorithm for IMEI validation.</summary>
    private static bool LuhnCheck(string number)
    {
        int sum = 0;
        bool alt = false;
        for (int i = number.Length - 1; i >= 0; i--)
        {
            int n = number[i] - '0';
            if (alt) { n *= 2; if (n > 9) n -= 9; }
            sum += n;
            alt = !alt;
        }
        return sum % 10 == 0;
    }
}