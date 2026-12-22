using CommunityToolkit.Maui.Core;

namespace PickerRepro;

public static class MauiProgram
{
	public static MauiApp CreateMauiApp() => MauiApp.CreateBuilder().UseMauiApp<App>().UseMauiCommunityToolkitCore().Build();
}

public class App : Application
{
	protected override Window CreateWindow(IActivationState? activationState) => new(new MainPage());
}
