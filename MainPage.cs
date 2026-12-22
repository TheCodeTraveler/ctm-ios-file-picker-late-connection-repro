using CommunityToolkit.Maui.Storage;
using Foundation;
using UIKit;

namespace PickerRepro;

public class MainPage : ContentPage
{
	readonly Label status = new() { HorizontalOptions = LayoutOptions.Center };

	public MainPage()
	{
		var saveButton = new Button { Text = "Open the save picker and cancel the save" };
		saveButton.Clicked += async (_, _) => await SaveAndCancelAsync();
		Content = new VerticalStackLayout { Padding = 30, Spacing = 20, VerticalOptions = LayoutOptions.Center, Children = { saveButton, status } };

		if (Environment.GetEnvironmentVariable("REPRO_AUTORUN") is "1")
		{
			Loaded += async (_, _) => await SaveAndCancelAsync();
		}
	}

	void Report(string message)
	{
		Console.WriteLine($"REPRO {DateTime.UtcNow:HH:mm:ss.fff} {message}");
		status.Text = message;
	}

	async Task SaveAndCancelAsync()
	{
		// Loads Apple's DocumentManager framework, so that the probe finds its class
		using (new UIDocumentPickerViewController([NSUrl.CreateFileUrl(FileSystem.CacheDirectory, true)], true))
		{
			Probe.Install();
		}

		await Task.Delay(1000);
		Report("OPENING THE PICKER");
		using var cancellation = new CancellationTokenSource();
		var saveTask = FileSaver.Default.SaveAsync("report.txt", new MemoryStream([1, 2, 3]), cancellation.Token);
		// A save that is canceled earlier than this never shows a picker
		await WaitUntilThePickerIsBeingPresentedAsync();
		await cancellation.CancelAsync();
		var result = await saveTask;
		Report($"SAVE RETURNED canceled={result.IsCancelled}");

		await Task.Delay(TimeSpan.FromSeconds(45));
		Report("DONE");
	}

	async Task WaitUntilThePickerIsBeingPresentedAsync()
	{
		while ((Window?.Handler?.PlatformView as UIWindow)?.RootViewController?.PresentedViewController is not UIDocumentPickerViewController)
		{
			await Task.Delay(1);
		}
	}
}
