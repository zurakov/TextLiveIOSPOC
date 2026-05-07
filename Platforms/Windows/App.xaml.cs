using Microsoft.Maui;
using Microsoft.Maui.Hosting;
using Microsoft.UI.Xaml;
using TextLiveIOSPOC;

namespace TextLiveIOSPOC.WinUI;

public partial class App : MauiWinUIApplication
{
    public App()
    {
    }

    protected override MauiApp CreateMauiApp() => MauiProgram.CreateMauiApp();
}
