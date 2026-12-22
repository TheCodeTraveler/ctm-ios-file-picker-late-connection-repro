# ctm-ios-file-picker-late-connection-repro

On iOS, `CommunityToolkit.Maui`'s `FileSaver` and `FolderPicker` release their `UIDocumentPickerViewController` 3 seconds after it leaves the screen. When iOS's picker process is slower than that, it still talks to the released picker. On iOS 18 and earlier, that can end the app:

```
*** Terminating app due to uncaught exception 'NSInternalInconsistencyException',
reason: 'DocumentManager service tried to send a message to a deallocated host proxy'
```

- Issue: https://github.com/CommunityToolkit/Maui/issues/3584
- CI: https://github.com/TheCodeTraveler/ctm-ios-file-picker-late-connection-repro/actions/runs/51073242132

## What it shows

iOS shows the picker from a separate process (`com.apple.DocumentManager.Service`). When that process connects, iOS loads an inner view controller (`DOCRemoteViewController`) in the app, which receives the process's messages. The picker keeps it alive.

`repro.py` cancels a save as soon as the picker opens and pauses the picker process, the way an overloaded device does. With toolkit 18.0.0, iOS then loads the inner view controller **after** the toolkit released the picker, and frees it a moment later. Every message that arrives after that throws the exception above.

| Run | Result |
| --- | --- |
| Toolkit 18.0.0, picker process not paused (control) | loaded while the picker is alive |
| Toolkit 18.0.0, picker process paused | **loaded after the picker was freed** |
| Fixed toolkit, picker process paused | loaded while the picker is alive |

The exception itself is a race that needs a badly overloaded machine. This repro shows the state that leads to it every time; it does not force the exception. The crash itself was seen in the toolkit's [CI on iOS 17.5](https://github.com/CommunityToolkit/Maui/actions/runs/51025950777/job/157543109677).

## Run it

On a Mac with Xcode 27, the .NET SDK from `global.json` and the MAUI workload (`dotnet workload install maui-ios`):

```bash
dotnet build -c Release
xcrun simctl boot <udid>
xcrun simctl install <udid> bin/Release/net11.0-ios/iossimulator-arm64/PickerRepro.app
python3 repro.py <udid> 0     # control
python3 repro.py <udid> 15    # bug: exit code 1
```

To try a toolkit source checkout, build with `-p:ToolkitSource=<path to CommunityToolkit/Maui>`.
