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
		using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(10));
		var result = await FileSaver.Default.SaveAsync("report.txt", new MemoryStream([1, 2, 3]), cancellation.Token);
		Report($"SAVE RETURNED canceled={result.IsCancelled}");

		await Task.Delay(TimeSpan.FromSeconds(25));
		Report("DONE");
	}
}
