using System.Runtime.InteropServices;

namespace UnityEngine {
    public static class Application { public static bool isFocused=true; }
}

namespace RatkinSettingsEntryProof {
    // Implements only user32's transport. The hook, HWND/message filtering, press
    // lifetime, settings Draw and window close decisions are the selected source.
    static class PosterWindowMessages {
        internal delegate nint Hook(int code,nint wParam,nint data);
        [StructLayout(LayoutKind.Sequential)]
        struct CwpStruct { internal nint lParam,wParam; internal uint message; internal nint hwnd; }

        internal delegate nint SubclassProc(nint hwnd,uint message,nint wParam,nint lParam,nuint id,nuint data);
        static readonly Dictionary<(nint,nuint),SubclassProc> subclasses=new();
        internal static nint GetActiveWindow()=>87;
        internal static bool SetWindowSubclass(nint hwnd,SubclassProc callback,nuint id,nuint data){
            if(hwnd!=GetActiveWindow()||subclasses.ContainsKey((hwnd,id)))return false;
            subclasses.Add((hwnd,id),callback);return true;
        }
        internal static bool RemoveWindowSubclass(nint hwnd,SubclassProc callback,nuint id)=>subclasses.Remove((hwnd,id));
        internal static nint DefSubclassProc(nint hwnd,uint message,nint wParam,nint lParam)=>0;
        static nint next;
        static readonly Dictionary<nint,Hook> hooks=new();
        internal static int Listeners=>hooks.Count+subclasses.Count;
        internal static bool CanRegister=true;
        internal static nint GetForegroundWindow()=>87;
        internal static uint GetWindowThreadProcessId(nint hwnd,out uint pid){
            pid=(uint)Environment.ProcessId;return 3;
        }
        internal static nint SetWindowsHookExW(int kind,Hook callback,nint module,uint thread){
            if(kind!=4||module!=0||thread!=3)throw new Exception("Not observing the game window thread");
            if(!CanRegister)return 0;
            hooks.Add(++next,callback);return next;
        }
        internal static bool UnhookWindowsHookEx(nint hook)=>hooks.Remove(hook);
        internal static nint CallNextHookEx(nint hook,int code,nint wParam,nint data)=>0;

        static void Send(nint hwnd,uint message,nint wParam){
            var data=Marshal.AllocHGlobal(Marshal.SizeOf<CwpStruct>());
            try{
                Marshal.StructureToPtr(new CwpStruct{hwnd=hwnd,message=message,wParam=wParam},data,false);
                foreach(var hook in hooks.Values.ToArray())hook(0,0,data);
                foreach(var entry in subclasses.ToArray())
                    if(entry.Key.Item1==hwnd)entry.Value(hwnd,message,wParam,0,entry.Key.Item2,0);
            }finally{Marshal.FreeHGlobal(data);}
        }
        internal static void LoseAndRegainFocus(){
            UnityEngine.Application.isFocused=false;
            Send(87,0x001c,0); // WM_ACTIVATEAPP(false); no IMGUI event is dispatched.
            UnityEngine.Application.isFocused=true;
            Send(87,0x001c,1);
        }
        internal static void UnrelatedMessage(){
            Send(86,0x0006,0); // another window deactivates
            Send(87,0x0008,85); // a child control takes keyboard focus inside the active game
            Send(87,0x001c,1); // activation, not deactivation
        }
    }
}
