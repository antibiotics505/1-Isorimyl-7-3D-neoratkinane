// Real user32 activation and the selected checkout's complete GUI draw / close decision.
// Host mouse events run on this same thread. No GUI call or release runs between activations.
using RatkinSettingsEntryProof;
using UnityEngine;
using Verse;

if(!OperatingSystem.IsWindows()){
    Console.Error.WriteLine("Compiled desktop probe; an interactive Windows desktop is required.");return 2;
}
int failures=0;
void Check(string name,bool ok){
    Console.WriteLine($"{(ok?"PASS":"FAIL")} {name}");if(!ok)failures++;
}
nint game=Desktop.Open("Ratkin poster"), other=Desktop.Open("Second window");
try{
    Desktop.SetForegroundWindow(game);
    if(game==0||other==0||Desktop.GetForegroundWindow()!=game){
        Console.Error.WriteLine("Could not activate the foreground test window.");return 2;
    }
    DevelopmentHtmlSession page=null;
    SettingsEntryRoute.Configure(()=>{page=new();page.Claim();page.SupplyRaster();return page;});
    UI.screenWidth=1200;UI.screenHeight=900;Prefs.UIScale=1;
    void Input(EventType type,Vector2 point=default){
        Event.current=new(){type=type,mousePosition=point,button=0};
        if(type==EventType.Repaint)Time.frameCount++;
        Find.WindowStack.Current.WindowOnGUI();
    }
    Vector2 Open(){
        Find.WindowStack.Current?.Close();GUI.Draws.Clear();SettingsEntryRoute.TryOpen();Input(EventType.Repaint);
        if(GUI.Draws.Last().Token!=81)throw new Exception("Opening raster did not draw");
        var button=V107OpeningPoster.CloseBounds(GUI.Draws.Last().Slot);
        return new(button.x+button.width/2,button.y+button.height/2);
    }
    foreach(bool firstLiveFrame in new[]{false,true}){
        Vector2 button=Open();Input(EventType.MouseDown,button);
        Desktop.SetActiveWindow(other);
        if(Desktop.GetActiveWindow()!=other){Console.Error.WriteLine("Second window did not activate.");return 2;}
        Desktop.SetActiveWindow(game);
        if(Desktop.GetActiveWindow()!=game){Console.Error.WriteLine("First window did not reactivate.");return 2;}
        if(firstLiveFrame){page.DeliverOpening(42);Input(EventType.Repaint);}
        Input(EventType.MouseUp,button);
        Check("a native activation round trip leaves the "+(firstLiveFrame?"live page":"poster")+" open",Find.WindowStack.Current!=null);
    }
    Vector2 close=Open();Input(EventType.MouseDown,close);Input(EventType.MouseDrag,new(8,8));
    Input(EventType.MouseDrag,close);Input(EventType.MouseUp,close);
    Check("an uninterrupted focused drag out and back still closes",Find.WindowStack.Current==null);
    return failures==0?0:1;
}finally{
    Find.WindowStack.Current?.Close();
    if(other!=0)Desktop.DestroyWindow(other);
    if(game!=0)Desktop.DestroyWindow(game);
}

namespace RatkinSettingsEntryProof {
    partial class DevelopmentHtmlSession {
        internal void SupplyRaster(){
            openingPoster=new byte[initial.Width*initial.Height*4];openingPoster[0]=81;
        }
    }
}
namespace UnityEngine {
    // A round trip between GUI events leaves this sampled value unchanged.
    public static class Application {public static bool isFocused=>true;}
}
