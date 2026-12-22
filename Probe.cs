using System.Runtime.InteropServices;
using ObjCRuntime;

namespace PickerRepro;

// Logs when UIKit loads and frees the picker's inner view controller, the object that iOS's picker process sends its messages to.
static unsafe class Probe
{
	const string objc = "/usr/lib/libobjc.dylib";
	static delegate* unmanaged<IntPtr, IntPtr, void> originalDealloc, originalViewDidLoad, originalPickerDealloc;
	static bool isInstalled;

	[DllImport(objc)] static extern IntPtr objc_getClass(string name);
	[DllImport(objc)] static extern IntPtr sel_registerName(string name);
	[DllImport(objc)] static extern IntPtr class_getMethodImplementation(IntPtr type, IntPtr selector);
	[DllImport(objc)] static extern IntPtr class_replaceMethod(IntPtr type, IntPtr selector, IntPtr implementation, string types);

	public static void Install()
	{
		if (isInstalled)
		{
			return;
		}

		isInstalled = true;
		var remote = objc_getClass("DOCRemoteViewController");
		var picker = objc_getClass("UIDocumentPickerViewController");
		if (remote == IntPtr.Zero)
		{
			throw new InvalidOperationException("DOCRemoteViewController was not found.");
		}

		originalDealloc = (delegate* unmanaged<IntPtr, IntPtr, void>)Replace(remote, "dealloc", (IntPtr)(delegate* unmanaged<IntPtr, IntPtr, void>)&OnDealloc);
		originalViewDidLoad = (delegate* unmanaged<IntPtr, IntPtr, void>)Replace(remote, "viewDidLoad", (IntPtr)(delegate* unmanaged<IntPtr, IntPtr, void>)&OnViewDidLoad);
		originalPickerDealloc = (delegate* unmanaged<IntPtr, IntPtr, void>)Replace(picker, "dealloc", (IntPtr)(delegate* unmanaged<IntPtr, IntPtr, void>)&OnPickerDealloc);
	}

	static IntPtr Replace(IntPtr type, string name, IntPtr implementation)
	{
		var selector = sel_registerName(name);
		var original = class_getMethodImplementation(type, selector);
		class_replaceMethod(type, selector, implementation, "v@:");
		return original;
	}

	static void Log(string message) => Console.WriteLine($"REPRO {DateTime.UtcNow:HH:mm:ss.fff} {message}");

	[UnmanagedCallersOnly]
	static void OnDealloc(IntPtr self, IntPtr selector)
	{
		Log($"INNER FREED {self:x}");
		originalDealloc(self, selector);
	}

	[UnmanagedCallersOnly]
	static void OnViewDidLoad(IntPtr self, IntPtr selector)
	{
		Log($"INNER LOADED {self:x}");
		originalViewDidLoad(self, selector);
	}

	[UnmanagedCallersOnly]
	static void OnPickerDealloc(IntPtr self, IntPtr selector)
	{
		Log($"PICKER FREED {self:x}");
		originalPickerDealloc(self, selector);
	}
}
