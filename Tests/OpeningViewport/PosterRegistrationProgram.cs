using RatkinSettingsEntryProof;
using UnityEngine;
using Verse;

int failures=0;
void Check(string name,bool pass){
    Console.WriteLine($"{(pass?"PASS":"FAIL")} {name}");
    if(!pass)failures++;
}
#if REAL_ACTIVATION
if(!OperatingSystem.IsWindows()){Console.Error.WriteLine("Built desktop replay. Run from an interactive Windows desktop.");return 2;}
nint game=Desktop.Open("Poster click"),other=Desktop.Open("Second window");
Desktop.SetForegroundWindow(game);
if(game==0||other==0||Desktop.GetForegroundWindow()!=game)throw new InvalidOperationException("Could not focus the test window");
void AwayAndBack(){
    Desktop.SetActiveWindow(other);
    if(Desktop.GetActiveWindow()!=other)throw new InvalidOperationException("No loss of activation");
    Desktop.SetActiveWindow(game);
    if(Desktop.GetActiveWindow()!=game)throw new InvalidOperationException("No return to the original window");
}
#else
void AwayAndBack()=>PosterWindowMessages.LoseAndRegainFocus();
#endif
DevelopmentHtmlSession page=null;
SettingsEntryRoute.Configure(()=>{page=new();page.Claim();page.SupplyRaster();return page;});
UI.screenWidth=1200;UI.screenHeight=900;Prefs.UIScale=1;
void Input(EventType type,Vector2 point=default){
    Event.current=new(){type=type,mousePosition=point,button=0};
    if(type==EventType.Repaint)Time.frameCount++;
    Find.WindowStack.Current.WindowOnGUI();
}
Vector2 Open(){
    Find.WindowStack.Current?.Close();
    GUI.Draws.Clear();SettingsEntryRoute.TryOpen();page.ConnectPeer().GetAwaiter().GetResult();
    Input(EventType.Repaint);
    if(GUI.Draws.Last().Token!=81)throw new Exception("Missing poster");
    var button=V107OpeningPoster.CloseBounds(GUI.Draws.Last().Slot);
    return new(button.x+button.width/2,button.y+button.height/2);
}
try{
    foreach(var fault in new[]{Fault.None,Fault.NoThread,Fault.NoHook,Fault.NoForeground}){
        foreach(bool live in new[]{false,true}){
            foreach(bool deactivated in new[]{true,false}){
                RegistrationFaults.Failure=fault;
                var button=Open();var window=Find.WindowStack.Current;
                Input(EventType.MouseDown,button);
                if(deactivated)AwayAndBack();
                if(live){page.DeliverOpening(42);Input(EventType.Repaint);}
                Input(EventType.MouseUp,button);
                int expected=deactivated?0:1;
                string phase=live?"first live frame":"poster";
                string label=$"{fault} {phase} {(deactivated?"after reactivation":"while focused")}";
                Console.WriteLine($"{label} close calls {window.CloseCalls}");
                Check($"{label} closes {expected} times",window.CloseCalls==expected);
                Check($"{label} emits no guest mouse release",!page.Drain().Any(p=>p.GetProperty("type").GetString()=="mouseUp"));
            }
        }
    }
    foreach(var fault in new[]{Fault.NoObserver,Fault.SubclassRejected,Fault.ForeignOwner}){
        RegistrationFaults.Failure=fault;
        var button=Open();var window=Find.WindowStack.Current;
        Input(EventType.MouseDown,button);AwayAndBack();Input(EventType.MouseUp,button);
        Check($"{fault} preserves the window when no activation history is available",window.CloseCalls==0);
        RegistrationFaults.Failure=Fault.None;
        if(window.CloseCalls!=0){button=Open();window=Find.WindowStack.Current;}
        Input(EventType.MouseDown,button);Input(EventType.MouseUp,button);
        Check($"{fault} permits a fresh click as soon as observation is available",window.CloseCalls==1);
    }
    return failures==0?0:1;
}finally{
    Find.WindowStack.Current?.Close();
#if REAL_ACTIVATION
    if(other!=0)Desktop.DestroyWindow(other);
    if(game!=0)Desktop.DestroyWindow(game);
#endif
}

enum Fault { None,NoThread,NoHook,NoForeground,NoObserver,SubclassRejected,ForeignOwner }
static class RegistrationFaults {
    internal static Fault Failure;
    internal static nint GetForegroundWindow()=>Failure==Fault.NoForeground?0:PosterWindowMessages.GetForegroundWindow();
    internal static uint GetWindowThreadProcessId(nint hwnd,out uint process){
        if(hwnd==0||Failure is Fault.NoThread or Fault.NoObserver){process=0;return 0;}
        uint thread=PosterWindowMessages.GetWindowThreadProcessId(hwnd,out process);
        if(Failure==Fault.ForeignOwner)process=unchecked((uint)Environment.ProcessId+1);
        return thread;
    }
    internal static nint SetWindowsHookExW(int kind,PosterWindowMessages.Hook callback,nint module,uint thread)=>
        Failure is Fault.NoHook or Fault.SubclassRejected?0:PosterWindowMessages.SetWindowsHookExW(kind,callback,module,thread);
#if HAS_SUBCLASS
    internal static bool SetWindowSubclass(nint hwnd,PosterWindowMessages.SubclassProc callback,nuint id,nuint data)=>
        Failure!=Fault.SubclassRejected&&PosterWindowMessages.SetWindowSubclass(hwnd,callback,id,data);
#endif
    internal static nint GetActiveWindow()=>Failure==Fault.NoObserver?0:
#if REAL_ACTIVATION
        Desktop.GetActiveWindow();
#else
        PosterWindowMessages.GetActiveWindow();
#endif
}
namespace RatkinSettingsEntryProof {
    partial class DevelopmentHtmlSession {
        internal void SupplyRaster(){openingPoster=new byte[initial.Width*initial.Height*4];openingPoster[0]=81;}
    }
}
#if REAL_ACTIVATION
namespace UnityEngine {public static class Application {public static bool isFocused=>true;}}
#endif
