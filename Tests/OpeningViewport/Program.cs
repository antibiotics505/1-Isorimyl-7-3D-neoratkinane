using RatkinSettingsEntryProof;
using UnityEngine;
using Verse;

int failures=0;
var sessions=new List<DevelopmentHtmlSession>();
void Host(int w,int h,float scale){UI.screenWidth=w;UI.screenHeight=h;Prefs.UIScale=scale;}
void Paint(double at){Event.current.type=EventType.Repaint;Time.realtimeSinceStartupAsDouble=at;Find.WindowStack.Current.WindowOnGUI();}
void Check(string name,bool result){Console.WriteLine($"{(result?"PASS":"FAIL")} {name}");if(!result)failures++;}
DevelopmentHtmlSession Begin(int w=836,int h=536,float dpi=1){
    Find.WindowStack.Current?.Close();
    sessions.Clear();DevelopmentHtmlSession.Visible.Clear();Texture2D.Uploads.Clear();GUI.Draws.Clear();GUI.RetainedDraws=0;Host(w,h,dpi);
    SettingsEntryRoute.TryOpen();
    return sessions.Single();
}
var visible=DevelopmentHtmlSession.Visible;
SettingsEntryRoute.Configure(()=>{
    var s=new DevelopmentHtmlSession();
    sessions.Add(s);return s;
});

foreach(bool uploaded in new[]{false,true}){
    var a=Begin();
    if(uploaded)a.UploadWhileParked(11);else a.DeliverOpening(11);
    Host(636,436,1);Paint(1);Paint(1.03);
    bool hidden=visible.Count==0&&sessions.Count==1;
    Paint(1.15);var b=sessions.Last();a.DeliverOpening(12);b.DeliverOpening(21);Paint(1.16);
    Check(uploaded?"unseen pre-uploaded old surface stays hidden":"wrong first queued frame stays hidden",
        hidden&&a.Disposed&&sessions.Count==2&&visible.SequenceEqual(new[]{21})&&Find.WindowStack.Current.windowRect.width==636);
}
{
    var a=Begin();a.DeliverOpening(31);Host(436,286,2);Paint(2);Paint(2.13);
    var b=sessions.Last();b.DeliverOpening(32);Paint(2.14);
    Check("equal physical extent with a different DPI needs new authored layout",a.Disposed&&visible.SequenceEqual(new[]{32}));
}
{
    var a=Begin();a.DeliverOpening(41);Host(636,436,1);Paint(3);Host(836,536,1);Paint(3.01);
    Check("return before first paint uses matching single parked frame",sessions.Count==1&&!a.Disposed&&visible.SequenceEqual(new[]{41}));
}
{
    var a=Begin();a.DeliverOpening(51);
    for(int i=0;i<20;i++){Host(636+i,436,1);Paint(4+i*.01);}
    bool coalesced=sessions.Count==1&&visible.Count==0;
    Paint(4.4);var b=sessions.Last();b.DeliverOpening(52);Paint(4.41);
    Check("rapid changes make one replacement after geometry settles",coalesced&&a.Disposed&&sessions.Count==2&&visible.SequenceEqual(new[]{52}));
}
{
    var a=Begin();a.DeliverOpening(61);Paint(5);
    Host(636,436,1);a.DeliverOpening(62);Paint(5.1);
    Host(836,536,1);a.DeliverResized(1,600,400,1,63);Paint(5.2);
    a.DeliverResized(2,800,500,1,64);Paint(5.3);
    Check("late frames during wide-narrow-wide keep last complete surface",sessions.Count==1&&visible.SequenceEqual(new[]{61,61,61,64}));
}
{
    var a=Begin(1800,1100,2.7f);a.DeliverOpening(71);Paint(6);a.DeliverOpening(72);Paint(6.1);
    Check("unchanged viewport accepts rounded capped initial layout",visible.SequenceEqual(new[]{71,72})&&sessions.Count==1);
}
{
    var a=Begin();a.PosterWasPainted(81);
    Host(636,436,1);Paint(7);Paint(7.13);
    var b=sessions.Last();Paint(7.14);b.DeliverOpening(82);Paint(7.15);
    Check("painted native poster stays visible until a matching web frame",visible.SequenceEqual(new[]{81,81,81,81,82})&&GUI.RetainedDraws==3);
    Check("replacement gets a fresh deadline and skips synchronous close diagnostics",a.Disposed&&!a.WroteCloseDiagnostics&&b.Request>a.Request);
    Check("window retains camera capture and cancel behavior",Find.WindowStack.Current.preventCameraMotion&&Find.WindowStack.Current.closeOnCancel);
    Find.WindowStack.Current.OnCancelKeyPressed();
    // A painted page routes Escape to its editor. A real guest close retires the window.
    bool keyHandled=Event.current.type==EventType.Used;
    Find.WindowStack.Current?.Close();
    Check("cancel and close retire current page after replacement",keyHandled&&b.Disposed&&b.WroteCloseDiagnostics&&Find.WindowStack.Current==null);
}
{
    var a=Begin();a.DeliverOpening(91);Paint(8);
    a.DeliverOpening(92);
    a.OnNextTake(()=>a.DeliverResized(1,800,500,1,93));
    Paint(8.1);
    Check("epoch swap after Take returns stale bytes once without an upload",
        a.InitialReturnsOf(92)==1&&Texture2D.Uploads.SequenceEqual(new[]{91}));
    Check("epoch swap after Take still draws the previous texture in the same repaint",
        visible.SequenceEqual(new[]{91,91}));
    int draws=visible.Count;
    Paint(8.2);
    Check("matching successor appears on the next repaint after a Take race",
        visible.Count==draws+1&&visible[^1]==93&&Texture2D.Uploads.SequenceEqual(new[]{91,93})&&a.InitialReturnsOf(92)==1);
}
{
    var old=Begin();old.DeliverOpening(101);Paint(9);
    Find.WindowStack.Current.Close();SettingsEntryRoute.TryOpen();var next=sessions.Last();
    next.DeliverOpening(102);
    bool accepted=old.DeliverOpening(103);Paint(9.1);
    Check("closed generation rejects late frame after reopen and keeps the new surface",
        !accepted&&old.InitialReturnsOf(103)==1&&visible.SequenceEqual(new[]{101,102})&&Texture2D.Uploads.SequenceEqual(new[]{101,102}));
}
{
    void Input(EventType kind){Event.current.type=kind;Find.WindowStack.Current.WindowOnGUI();}
    foreach(var initialEvent in new[]{EventType.MouseDown,EventType.ScrollWheel}){
        var page=Begin(1200,900,1);
        page.DeliverOpening(111);Paint(10);
        Host(700,500,1);
        Input(initialEvent);
        Check($"{initialEvent} before first resize repaint is consumed without a stale hit",
            Event.current.type==EventType.Used&&page.Routed.Count==0);
        int priorDirectory=page.DirectoryPaints,priorPhoto=page.NativePhotoUpdates;
        Paint(10.1);
        var old=GUI.Draws.Last();
        Check($"width 1004 to 664 retains the full texture with live clip after {initialEvent}",
            old.Token==111&&old.Mode==ScaleMode.ScaleToFit&&old.Fits&&
            old.Slot.width<=700&&Find.WindowStack.Current.windowRect.width==700);
        Check($"frozen texture suspends photo and directory after {initialEvent}",page.HiddenPhotos==1&&
            page.DirectoryPaints==priorDirectory&&page.NativePhotoUpdates==priorPhoto);
        page.DeliverResized(1,664,464,1,112);
        Input(EventType.MouseDown);
        bool stillFrozen=Event.current.type==EventType.Used&&page.Routed.Count==0;
        Paint(10.3);Paint(10.5);
        Input(EventType.MouseDown);
        var fresh=GUI.Draws.Last();
        Check($"only exact successor restarts interaction after {initialEvent}",stillFrozen&&
            fresh.Token==112&&fresh.Mode==ScaleMode.StretchToFill&&fresh.Fits&&
            page.Routed.SequenceEqual(new[]{EventType.MouseDown})&&sessions.Count==1);
    }
    var dpi=Begin(1200,900,1);
    dpi.DeliverOpening(121);Paint(11);
    Host(700,500,2);Paint(11.1);
    var held=GUI.Draws.Last();
    Check("new DPI retains all four corners and fits the active window",held.Token==121&&held.Mode==ScaleMode.ScaleToFit&&held.Fits);
    Event.current.type=EventType.KeyDown;Event.current.keyCode=KeyCode.Escape;
    Find.WindowStack.Current.OnCancelKeyPressed();
    Check("Escape closes the frozen displayed page",dpi.Disposed&&Find.WindowStack.Current==null);
}
{
    var direct=Begin(1200,900,1);direct.UseDirectSettingsPage();
    direct.DeliverOpening(131);Paint(12);direct.pointerDown=true;
    Host(700,500,1);
    Event.current.type=EventType.MouseUp;Event.current.button=0;Find.WindowStack.Current.WindowOnGUI();
    bool releaseConsumed=Event.current.type==EventType.Used&&!direct.pointerDown&&direct.Routed.Count==0;
    Paint(12.1);var old=GUI.Draws.Last();
    Check("a direct displayed settings page fits its frozen texture and clears local released button",
        releaseConsumed&&!direct.Disposed&&old.Token==131&&old.Mode==ScaleMode.ScaleToFit&&old.Fits);
}
{
    var page=Begin(1200,900,1);page.DeliverOpening(141);Paint(13);
    Host(700,500,1);Paint(13.1);Paint(13.3); // The narrow request is now outstanding.
    Host(1200,900,1);page.DeliverOpening(142);Paint(13.35);
    Check("old epoch cannot overwrite frozen wide texture while a narrow request is pending",
        visible[^1]==141&&!Texture2D.Uploads.Contains(142)&&GUI.Draws.Last().Mode==ScaleMode.ScaleToFit);
    page.DeliverResized(1,664,464,1,143);Paint(13.4);Paint(13.6);
    bool frozen=visible[^1]==141&&!Texture2D.Uploads.Contains(143);
    page.DeliverResized(2,1004,744,1,144);Paint(13.7);
    Check("late narrow receipt releases the pending request and matching wide successor resumes",
        frozen&&visible[^1]==144&&GUI.Draws.Last().Mode==ScaleMode.StretchToFill&&sessions.Count==1);
}
{
    var page=Begin(1200,900,1);page.DeliverOpening(151);Paint(14);
    Host(700,500,1);Paint(14.1);Paint(14.3);
    page.DeliverResized(1,664,464,1,152);page.UnevenProjection=true;Paint(14.4);
    bool fitted=GUI.Draws.Last().Mode==ScaleMode.ScaleToFit;
    Event.current.type=EventType.MouseDown;Find.WindowStack.Current.WindowOnGUI();
    bool protectedHit=Event.current.type==EventType.Used&&page.Routed.Count==0;
    page.UnevenProjection=false;Paint(14.55);Paint(14.7);
    Event.current.type=EventType.MouseDown;Find.WindowStack.Current.WindowOnGUI();
    Check("failed exact pixel mount keeps hit testing frozen until a real exact paint",
        fitted&&protectedHit&&page.Routed.SequenceEqual(new[]{EventType.MouseDown})&&GUI.Draws.Last().Mode==ScaleMode.StretchToFill);
}
return failures==0?0:1;
