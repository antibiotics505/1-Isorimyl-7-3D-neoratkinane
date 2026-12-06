using System.Runtime.InteropServices;

namespace RatkinSettingsEntryProof;

// ConfigureWebSettings installs this renderer only on Windows. The hook is restricted
// to the foreground game's own window thread; no other application's messages are read.
internal static class PosterWindowMessages {
    internal delegate nint Hook(int code,nint wParam,nint data);

    [DllImport("user32.dll")]
    internal static extern nint GetForegroundWindow();
    [DllImport("user32.dll")]
    internal static extern uint GetWindowThreadProcessId(nint window,out uint process);
    [DllImport("user32.dll", ExactSpelling=true)]
    internal static extern nint SetWindowsHookExW(int kind,Hook callback,nint module,uint thread);
    [DllImport("user32.dll")]
    internal static extern bool UnhookWindowsHookEx(nint hook);
    [DllImport("user32.dll")]
    internal static extern nint CallNextHookEx(nint hook,int code,nint wParam,nint data);
}
