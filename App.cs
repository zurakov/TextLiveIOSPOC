namespace TextLiveIOSPOC;

public class App : Application
{
    public App() 
    {
    }

    protected override Window CreateWindow(IActivationState? activationState)
        => new Window(new NavigationPage(new MainPage()));
}