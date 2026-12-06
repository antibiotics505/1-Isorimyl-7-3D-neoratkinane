using System.Runtime.InteropServices;

static class Desktop {
    [DllImport("user32.dll")] internal static extern nint GetForegroundWindow();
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
