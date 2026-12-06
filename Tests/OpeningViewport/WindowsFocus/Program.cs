using System.Runtime.InteropServices;
using RatkinSettingsEntryProof;

if(!OperatingSystem.IsWindows()){
    Console.Error.WriteLine("Requires an interactive Windows desktop.");return 2;
}
nint game=Desktop.Open("Poster focus replay");
nint other=Desktop.Open("Second window");
try{
    Desktop.SetForegroundWindow(game);
    if(game==0||other==0||PosterWindowMessages.GetForegroundWindow()!=game){
        Console.Error.WriteLine("Windows did not activate the test window. Run from the foreground desktop.");
        return 2;
    }
    using var old=PosterFocusPress.Begin();
    if(old?.Held!=true){Console.WriteLine("FAIL press installed on active window");return 1;}
    // Both windows belong to this process. user32 dispatches actual WM_ACTIVATE
    // messages as it changes the active window; there is no Draw or MouseUp.
    Desktop.SetActiveWindow(other);
    if(Desktop.GetActiveWindow()!=other){Console.Error.WriteLine("Second window did not activate.");return 2;}
    Desktop.SetActiveWindow(game);
    if(Desktop.GetActiveWindow()!=game){Console.Error.WriteLine("Game window did not reactivate.");return 2;}
    bool cancelled=!old.Held;
    Console.WriteLine((cancelled?"PASS ":"FAIL ")+"native loss and return retire the original press without a GUI call");
    using var fresh=PosterFocusPress.Begin();
    bool valid=fresh?.Held==true;
    Console.WriteLine((valid?"PASS ":"FAIL ")+"reactivation accepts a fresh gesture");
    return cancelled&&valid?0:1;
}finally{
    if(other!=0)Desktop.DestroyWindow(other);
    if(game!=0)Desktop.DestroyWindow(game);
}

static class Desktop {
    internal static nint Open(string title)=>CreateWindowExW(0,"STATIC",title,0x10cf0000,
        100,100,320,120,0,0,0,0);
    [DllImport("user32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern nint CreateWindowExW(uint ex,string kind,string title,uint style,int x,int y,
        int w,int h,nint owner,nint menu,nint instance,nint param);
    [DllImport("user32.dll")] internal static extern bool DestroyWindow(nint window);
    [DllImport("user32.dll")] internal static extern bool SetForegroundWindow(nint window);
    [DllImport("user32.dll")] internal static extern nint SetActiveWindow(nint window);
    [DllImport("user32.dll")] internal static extern nint GetActiveWindow();
}

namespace UnityEngine {
    // Intentionally true throughout. Only native activation can retire the old press.
    public static class Application { public static bool isFocused=>true; }
}
