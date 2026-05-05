using Plugin.Maui.OCR;
using System.Text.RegularExpressions;
using ClosedXML.Excel;
using Microsoft.Maui.Storage;

namespace TextLiveIOSPOC;

public class MainPage : ContentPage
{
    // ── Data ──────────────────────────────────────────────────────────────
    private readonly List<DeviceEntry> _entries = new();

    // ── UI references ──────────────────────────────────────────────────────
    private Label _statusLabel = null!;
    private VerticalStackLayout _entriesLayout = null!;
    private Button _uploadBtn = null!;
    private Button _processBtn = null!;

    // ── Photo slots for one device (IMEI / Info / Legal) ──────────────────
    private readonly FileResult?[] _slots = new FileResult?[3];
    private readonly Label[] _slotLabels = new Label[3];
    private readonly string[] _slotNames = { "1. IMEI Screen", "2. Info Screen", "3. Legal/Country Screen" };

    public MainPage()
    {
        Title = "iPhone Batch Scanner";

        // Slot buttons
        var slotStack = new VerticalStackLayout { Spacing = 6, Margin = new Thickness(16, 0) };
        for (int i = 0; i < 3; i++)
        {
            int idx = i;
            _slotLabels[i] = new Label
            {
                Text = $"{_slotNames[i]}: ✗ not selected",
                FontSize = 13,
                TextColor = Colors.OrangeRed
            };
            var btn = new Button
            {
                Text = $"📷 Select {_slotNames[i]}",
                FontSize = 13,
                Margin = new Thickness(0, 2)
            };
            btn.Clicked += (_, _) => OnSelectSlot(idx);
            slotStack.Children.Add(btn);
            slotStack.Children.Add(_slotLabels[i]);
        }

        _uploadBtn = new Button
        {
            Text = "✅ Add Device (scan 3 photos)",
            BackgroundColor = Colors.SteelBlue,
            TextColor = Colors.White,
            Margin = new Thickness(16, 8),
            IsEnabled = false
        };
        _uploadBtn.Clicked += OnAddDevice;

        _processBtn = new Button
        {
            Text = "📊 Process & Export Excel",
            BackgroundColor = Colors.SeaGreen,
            TextColor = Colors.White,
            Margin = new Thickness(16, 4),
            IsEnabled = false
        };
        _processBtn.Clicked += OnProcessAndExport;

        _statusLabel = new Label
        {
            Text = "Select 3 photos for a device, then tap Add Device.",
            Margin = new Thickness(16, 4),
            FontSize = 13,
            TextColor = Colors.Gray
        };

        _entriesLayout = new VerticalStackLayout { Spacing = 4, Margin = new Thickness(16, 0) };

        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Spacing = 8,
                Children =
                {
                    new Label { Text = "─ Per-Device Photos ─", FontAttributes = FontAttributes.Bold, Margin = new Thickness(16, 12, 16, 0) },
                    slotStack,
                    _uploadBtn,
                    _statusLabel,
                    new BoxView { HeightRequest = 1, Color = Colors.LightGray, Margin = new Thickness(16, 4) },
                    new Label { Text = "─ Queued Devices ─", FontAttributes = FontAttributes.Bold, Margin = new Thickness(16, 0) },
                    _entriesLayout,
                    _processBtn
                }
            }
        };
    }

    // ─────────────────────────────────────────────────────────────────────
    //  Photo selection
    // ─────────────────────────────────────────────────────────────────────
    private async void OnSelectSlot(int idx)
    {
        try
        {
            var result = await FilePicker.Default.PickAsync(new PickOptions
            {
                PickerTitle = $"Select {_slotNames[idx]}",
                FileTypes = FilePickerFileType.Images
            });
            if (result != null)
            {
                _slots[idx] = result;
                _slotLabels[idx].Text = $"{_slotNames[idx]}: ✓ {Path.GetFileName(result.FileName)}";
                _slotLabels[idx].TextColor = Colors.SeaGreen;
                _uploadBtn.IsEnabled = _slots.All(s => s != null);
            }
        }
        catch (Exception ex)
        {
            _statusLabel.Text = $"Error picking image: {ex.Message}";
        }
    }

    // ─────────────────────────────────────────────────────────────────────
    //  Add device – OCR the 3 slots and build a DeviceEntry
    // ─────────────────────────────────────────────────────────────────────
    private async void OnAddDevice(object? sender, EventArgs e)
    {
        _uploadBtn.IsEnabled = false;
        _statusLabel.Text = "Running OCR on 3 photos…";

        try
        {
            await OcrPlugin.Default.InitAsync();

            string[] texts = new string[3];
            for (int i = 0; i < 3; i++)
            {
                texts[i] = await RunOcr(_slots[i]!);
            }

            var entry = ParseAllTexts(texts[0], texts[1], texts[2]);
            entry.No = _entries.Count + 1;

            // Keep raw bytes for the Excel image columns
            for (int i = 0; i < 3; i++)
            {
                using var s = await _slots[i]!.OpenReadAsync();
                using var ms = new MemoryStream();
                await s.CopyToAsync(ms);
                entry.ImageBytes[i] = ms.ToArray();
            }

            _entries.Add(entry);
            AddEntryCard(entry);

            // Reset slots
            for (int i = 0; i < 3; i++)
            {
                _slots[i] = null;
                _slotLabels[i].Text = $"{_slotNames[i]}: ✗ not selected";
                _slotLabels[i].TextColor = Colors.OrangeRed;
            }

            _statusLabel.Text = $"Device #{entry.No} added. Select photos for the next device, or tap Export.";
            _processBtn.IsEnabled = true;
        }
        catch (Exception ex)
        {
            _statusLabel.Text = $"Error: {ex.Message}";
            _uploadBtn.IsEnabled = true;
        }
    }

    // ─────────────────────────────────────────────────────────────────────
    //  Process & Export
    // ─────────────────────────────────────────────────────────────────────
    private async void OnProcessAndExport(object? sender, EventArgs e)
    {
        _processBtn.IsEnabled = false;
        _statusLabel.Text = "Generating Excel…";

        try
        {
            string path = await BuildExcel();
            _statusLabel.Text = $"✅ Excel saved: {Path.GetFileName(path)}";

            // Share / open the file
            await Share.Default.RequestAsync(new ShareFileRequest
            {
                Title = "iPhone Device List",
                File = new ShareFile(path)
            });
        }
        catch (Exception ex)
        {
            _statusLabel.Text = $"Export error: {ex.Message}";
        }
        finally
        {
            _processBtn.IsEnabled = _entries.Count > 0;
        }
    }

    // ─────────────────────────────────────────────────────────────────────
    //  OCR helper
    // ─────────────────────────────────────────────────────────────────────
    private static async Task<string> RunOcr(FileResult file)
    {
        using var s = await file.OpenReadAsync();
        using var ms = new MemoryStream();
        await s.CopyToAsync(ms);
        var bytes = ms.ToArray();

        OcrResult? result = null;
        try
        {
            var opts = new OcrOptions.Builder().SetLanguage("ko").Build();
            result = await OcrPlugin.Default.RecognizeTextAsync(bytes, opts);
        }
        catch { /* ignore language errors */ }

        if (result == null || !result.Success)
            result = await OcrPlugin.Default.RecognizeTextAsync(bytes);

        return result?.AllText ?? string.Empty;
    }

    // ─────────────────────────────────────────────────────────────────────
    //  Parse data from 3 OCR texts
    //  Slot 0 = IMEI screen, Slot 1 = Info screen, Slot 2 = Legal screen
    // ─────────────────────────────────────────────────────────────────────
    private static DeviceEntry ParseAllTexts(string imeiText, string infoText, string legalText)
    {
        var entry = new DeviceEntry();

        // ── Info screen ─────────────────────────────────────────────────

        // Model name: Korean label first, then look for "iPhone XX Pro/Max/Plus/mini"
        // IMPORTANT: must require a word boundary after digits to avoid matching "18" from "18.6.2"
        entry.ModelName = ExtractValue(infoText, "모델명") ?? "";
        if (string.IsNullOrEmpty(entry.ModelName))
        {
            // Match "iPhone 11 Pro Max", "iPhone 13 mini", "iPhone 14 Plus" etc.
            // Require the model variant keyword OR a standalone model number followed by non-digit
            var m = Regex.Match(infoText,
                @"iPhone\s+(\d{1,2})\s*(Pro\s*Max|Pro|Plus|mini)\b",
                RegexOptions.IgnoreCase);
            if (m.Success)
                entry.ModelName = m.Value.Trim();
            else
            {
                // Plain "iPhone 11" style — must NOT be followed by a dot (avoids iOS version)
                m = Regex.Match(infoText, @"iPhone\s+(\d{1,2})(?!\s*\.\d)", RegexOptions.IgnoreCase);
                entry.ModelName = m.Success ? m.Value.Trim() : "";
            }
        }

        entry.ModelNumber = ExtractValue(infoText, "모델 번호")
                         ?? Regex.Match(infoText, @"[A-Z]{2,3}\d{2,3}[A-Z]{2}/[A-Z]").Value;
        entry.SerialNumber = ExtractValue(infoText, "일련 번호")
                          ?? Regex.Match(infoText, @"\b[A-Z0-9]{10,12}\b").Value;

        // iOS version: label first, then "18.6.2" style — skip anything that looks like a model number
        entry.IosVersion = ExtractValue(infoText, "iOS 버전") ?? "";
        if (string.IsNullOrEmpty(entry.IosVersion))
        {
            var vm = Regex.Match(infoText, @"(?:iOS\s+)(\d{1,2}\.\d+(?:\.\d+)?)", RegexOptions.IgnoreCase);
            entry.IosVersion = vm.Success ? vm.Groups[1].Value : "";
        }

        // ── IMEI screen ─────────────────────────────────────────────────
        // IMEI numbers are 15 digits, possibly space-separated in groups
        var imeiMatches = Regex.Matches(imeiText, @"\b(\d[\d\s]{12,17}\d)\b");
        var imeiClean = imeiMatches.Cast<Match>()
            .Select(m => Regex.Replace(m.Value, @"\s+", ""))
            .Where(s => s.Length == 15)
            .ToList();

        entry.Imei1 = imeiClean.Count > 0 ? imeiClean[0] : Regex.Replace(
            Regex.Match(imeiText, @"IMEI[\s:]+(\d[\d\s]{12,16}\d)").Groups[1].Value, @"\s+", "");
        entry.Imei2 = imeiClean.Count > 1 ? imeiClean[1] : Regex.Replace(
            Regex.Match(imeiText, @"IMEI2[\s:]+(\d[\d\s]{12,16}\d)").Groups[1].Value, @"\s+", "");

        // ── Legal screen – manufacture country ──────────────────────────
        // "제조국" is not on screen; we infer from regulatory IDs or model number suffix
        // Model numbers ending in KH/A → Korea, CH/A → China, LL/A → USA, etc.
        var country = InferCountry(entry.ModelNumber, legalText);
        entry.Country = country;

        return entry;
    }

    private static string InferCountry(string modelNumber, string legalText)
    {
        // Common Apple model suffix → country map
        if (!string.IsNullOrEmpty(modelNumber))
        {
            // e.g. MWC22KH/A  → KH = Korea
            var suffix = Regex.Match(modelNumber, @"[A-Z]{2}/[A-Z]$").Value;
            return suffix switch
            {
                "KH/A" => "한국",
                "CH/A" or "ZP/A" => "중국",
                "LL/A" => "미국",
                "B/A" => "영국",
                "J/A" => "일본",
                _ => ""
            };
        }

        // Fallback: look for Chinese regulatory text in legal screen
        if (legalText.Contains("MIIT") || legalText.Contains("CMIIT"))
            return "중국";

        return "";
    }

    private static string? ExtractValue(string text, string label)
    {
        var m = Regex.Match(text, $@"{label}\s*[>:]*\s*([^\n\r<>]+)", RegexOptions.IgnoreCase);
        return m.Success ? m.Groups[1].Value.Trim().Trim('>').Trim() : null;
    }

    // ─────────────────────────────────────────────────────────────────────
    //  UI card for each added entry
    // ─────────────────────────────────────────────────────────────────────
    private void AddEntryCard(DeviceEntry entry)
    {
        var card = new Border
        {
            Stroke = Colors.SteelBlue,
            StrokeThickness = 1,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 6 },
            Padding = 8,
            Content = new Label
            {
                Text = $"#{entry.No}  {entry.ModelName}\n" +
                       $"iOS: {entry.IosVersion}   Model#: {entry.ModelNumber}\n" +
                       $"Serial: {entry.SerialNumber}\n" +
                       $"IMEI: {entry.Imei1}\n" +
                       $"IMEI2: {entry.Imei2}\n" +
                       $"Country: {entry.Country}",
                FontSize = 12
            }
        };
        _entriesLayout.Children.Add(card);
    }

    // ─────────────────────────────────────────────────────────────────────
    //  Build Excel using ClosedXML
    //  Columns: NO | MODEL | 모델명/번호 | IMEI | 제조국 | IMEI사진 | 모델명사진 | 제조국사진
    // ─────────────────────────────────────────────────────────────────────
    private async Task<string> BuildExcel()
    {
        return await Task.Run(() =>
        {
            using var wb = new XLWorkbook();
            var ws = wb.Worksheets.Add("Sheet1");

            // Header row
            string[] headers = { "NO", "MODEL", "모델명/번호", "IMEI", "제조국",
                                  "IMEI번호 사진", "모델명/번호 사진", "제조국 사진" };
            for (int c = 0; c < headers.Length; c++)
            {
                var cell = ws.Cell(1, c + 1);
                cell.Value = headers[c];
                cell.Style.Font.Bold = true;
                cell.Style.Fill.BackgroundColor = XLColor.LightGray;
                cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            }

            int row = 2;
            foreach (var e in _entries)
            {
                ws.Cell(row, 1).Value = e.No;
                ws.Cell(row, 2).Value = e.ModelName;
                ws.Cell(row, 3).Value = e.ModelNumber;
                ws.Cell(row, 4).Value = e.Imei1;
                ws.Cell(row, 5).Value = e.Country;

                // Embed images
                EmbedImage(ws, row, 6, e.ImageBytes[0]);  // IMEI photo
                EmbedImage(ws, row, 7, e.ImageBytes[1]);  // Info photo
                EmbedImage(ws, row, 8, e.ImageBytes[2]);  // Legal photo

                ws.Row(row).Height = 80;
                row++;
            }

            // Auto-fit text columns
            for (int c = 1; c <= 5; c++)
                ws.Column(c).AdjustToContents();
            for (int c = 6; c <= 8; c++)
                ws.Column(c).Width = 18;

            string dir = FileSystem.Current.CacheDirectory;
            string path = Path.Combine(dir, $"iphone_list_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx");
            wb.SaveAs(path);
            return path;
        });
    }

    private static void EmbedImage(IXLWorksheet ws, int row, int col, byte[]? bytes)
    {
        if (bytes == null || bytes.Length == 0) return;
        try
        {
            using var ms = new MemoryStream(bytes);
            var img = ws.AddPicture(ms)
                        .MoveTo(ws.Cell(row, col))
                        .WithSize(120, 90);
        }
        catch { /* skip if image embed fails */ }
    }
}

// ── Model ─────────────────────────────────────────────────────────────────
public class DeviceEntry
{
    public int No { get; set; }
    public string ModelName { get; set; } = "";
    public string ModelNumber { get; set; } = "";
    public string SerialNumber { get; set; } = "";
    public string IosVersion { get; set; } = "";
    public string Imei1 { get; set; } = "";
    public string Imei2 { get; set; } = "";
    public string Country { get; set; } = "";
    public byte[]?[] ImageBytes { get; } = new byte[]?[3];
}