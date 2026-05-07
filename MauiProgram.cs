using Plugin.Maui.OCR;
using CommunityToolkit.Maui;

namespace TextLiveIOSPOC;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        try 
        {
            var builder = MauiApp.CreateBuilder();
            builder
                .UseMauiApp<App>()
                .UseMauiCommunityToolkit();
            
            return builder.Build();
        }
        catch (Exception ex)
        {
            Console.WriteLine("CRITICAL ERROR IN CreateMauiApp: " + ex.ToString());
            throw;
        }
    }
}
