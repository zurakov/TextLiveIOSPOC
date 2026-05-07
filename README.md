# iPhone Batch Scanner (POC)

This is a .NET 10 MAUI-based proof-of-concept application designed to scan iPhone diagnostic screens and export the data to a structured Excel report. It uses the native **Apple Vision framework** (on iOS/macOS) and **Windows.Media.Ocr** (on Windows) to perform high-accuracy text extraction.

---

## 🚀 How to Run on a New PC

### 1. Install Prerequisites
To build and run this app, the destination PC must have:
*   **Visual Studio 2022 (v17.12+)** or the **.NET 10 SDK**.
*   **.NET MAUI Workload**: Run this command in a terminal:
    ```powershell
    dotnet workload install maui ios maccatalyst
    ```

### 2. Install the Korean OCR Engine (Crucial)
By default, Windows only supports English OCR. To recognize the Korean labels (like "모델명" or "일련 번호"), you **must** install the Korean OCR component:

1.  Open **PowerShell as Administrator**.
2.  Run this command:
    ```powershell
    Add-WindowsCapability -Online -Name "Language.OCR~~~ko-KR~0.0.1.0"
    ```
3.  Restart the PC (optional but recommended).

### 3. Run the App
Open a terminal in the project folder and run:
```powershell
dotnet run -f net10.0-windows10.0.19041.0
```

---

## 📸 How to Use the App
The app is designed to scan **one device at a time** using three specific screenshots:

1.  **IMEI Screen**: The screen showing the IMEI/IMEI2 numbers.
2.  **Info Screen**: The "Settings > General > About" screen (shows Model, Serial, iOS version).
3.  **Legal Screen**: The "Settings > General > Legal & Regulatory" screen (used to infer manufacture country).

### Steps:
1.  **Select Photos**: Tap the camera buttons to select the 3 screenshots for the current device.
2.  **Add Device**: Once all 3 photos are selected, tap **"Add Device"**. The app will run OCR and display a card in the "Queued Devices" section.
3.  **Repeat**: Repeat for as many iPhones as you need to scan.
4.  **Export**: Tap **"Process & Export Excel"**. The app will generate an `.xlsx` file containing the structured data and **embedded photos** of the screens.

---

## 🛠️ Technical Details
*   **OCR**: Powered by `Plugin.Maui.OCR` (Native Windows/Apple engines).
*   **Excel**: Generated using `ClosedXML`.
*   **Logic**: Uses regex-based smart parsing to identify Model Names (e.g., iPhone 15 Pro Max) even if the Korean labels are partially obscured.
