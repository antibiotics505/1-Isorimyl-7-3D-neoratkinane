using System;

using UnityEngine;
using Verse;

namespace RatkinSettingsEntryProof;

// The public route is independent of the UI that supplies its button.
// Configure on the game thread once, after the actual renderer is ready.
public static class SettingsEntryRoute {

    static Func<ISettingsPageSession> openSession;
    internal static bool HasAuthoredPage=>openSession!=null;

    // Optional Workshop adapter. The official list and every alternative share the native settings session.
    static class VefMenu {
        const string VefAssembly="0ModSettingsFramework";
        sealed class OriginAction {
            internal readonly RimWorld.Page_ModsConfig Origin;
            internal OriginAction(RimWorld.Page_ModsConfig origin){Origin=origin;}
            internal void Open(){
                var stack=Find.WindowStack;
                if(stack==null||!stack.IsOpen(Origin))return;
                if(System.Environment.GetEnvironmentVariable("RATKIN_WGC_INPUT_QA")=="1")
                    Log.Message("[Ratkin settings QA] VEF menu row selected");
                TryOpenFromOrigin(stack,Origin);
            }
        }
        static Mod installedOwner;
        internal static void Install(Mod owner){
            if(installedOwner!=null)return;
            try{
                var assembly=System.Array.Find(System.AppDomain.CurrentDomain.GetAssemblies(),a=>a.GetName().Name==VefAssembly);
                var settingsType=assembly?.GetType("ModSettingsFramework.Page_ModsConfig_DoModInfo_Transpiler",false);
                if(settingsType==null)return;
                var method=HarmonyLib.AccessTools.Method(settingsType,"AddCustomMenuOptions",new[]{
                    typeof(System.Collections.Generic.List<FloatMenuOption>),typeof(ModMetaData),typeof(RimWorld.Page_ModsConfig)});
                if(method==null)return;
                var harmony=new HarmonyLib.Harmony("rimmod.ratkin.settings.vef");
                harmony.Patch(method,postfix:new HarmonyLib.HarmonyMethod(typeof(VefMenu),nameof(Append)));
                installedOwner=owner;
            }catch(System.Exception e){
                Verse.Log.Warning("[Ratkin settings] Optional VEF menu adapter: "+e.Message);
            }
        }
        internal static bool Matches(string actual,string target)=>target!=null&&string.Equals(actual,target,System.StringComparison.OrdinalIgnoreCase);

        static void Append(System.Collections.Generic.List<FloatMenuOption> __0,ModMetaData __1,RimWorld.Page_ModsConfig __2){
            if(__0==null||__1==null||__2==null||!HasAuthoredPage||!Matches(__1.PackageIdPlayerFacing,installedOwner?.Content.PackageIdPlayerFacing))return;
            if(__0.Exists(option=>option.action?.Target is OriginAction item&&ReferenceEquals(item.Origin,__2)))return;
            var label="ModOptions".Translate()+" · "+installedOwner.SettingsCategory();
            __0.Add(new FloatMenuOption(label,new OriginAction(__2).Open));
        }
    }
    internal static void InstallOptionalVefMenu(Mod owner)=>VefMenu.Install(owner);
    internal static long OpenRequestTicks {get;private set;}
    static readonly SingleSettingsWindow<WindowStack,Window> route=new();
    // Game UI thread. Returns false when this host cannot currently open settings.
    internal static bool IsOpen=>route.IsPresent(Find.WindowStack,(stack,window)=>stack.IsOpen(window));
    public static bool TryOpen()=>TryOpen(Find.WindowStack);
    internal static bool TryOpen(WindowStack stack)=>TryOpenFromOrigin(stack,null);
    internal static bool TryOpenFromOrigin(WindowStack stack,Window origin){
        if(openSession==null||stack==null||origin!=null&&!stack.IsOpen(origin))return false;
        return route.Open(stack,(s,w)=>s.IsOpen(w),(s,w)=>s.Add(w),()=>CreatePage(origin),RetirePage);
    }
    static void RetirePage(WindowStack stack,Window window){
        try{stack.TryRemove(window,false);}
        finally{((IndependentPage)window).DisposeSession();}
    }
    // Waylith can replay a window queued during Layout even if the window is covered at Repaint.
    internal static bool DrawUncoveredOrigin(Window __instance){
        if(Event.current?.type!=EventType.Repaint)return true;
        var stack=Find.WindowStack;
        return route.CurrentIn(stack,(s,w)=>s.IsOpen(w)) is not IndependentPage settings ||
            !ReferenceEquals(settings.Origin,__instance);
    }
    static Window CreatePage(Window origin)=>StartSession() is {} page ? new IndependentPage(page,origin) : null;
    static ISettingsPageSession StartSession(){
        OpenRequestTicks=System.Diagnostics.Stopwatch.GetTimestamp();
        try{return openSession();}
        catch(Exception e) when(e is not UnityEngine.ExitGUIException){
            Log.Warning("[Ratkin settings] Could not start the settings renderer: "+e);
            return null;
        }
    }
    internal static void Configure(Func<ISettingsPageSession> sessionFactory){
        if(sessionFactory==null)throw new ArgumentNullException(nameof(sessionFactory));
        if(openSession!=null)throw new InvalidOperationException("Settings route already configured");
        openSession=sessionFactory;
    }
    sealed class IndependentPage : Window {
        ISettingsPageSession session;
        bool closed;
        internal readonly Window Origin;
        internal IndependentPage(ISettingsPageSession page,Window origin){
            session=page??throw new ArgumentNullException(nameof(page));
            Origin=origin;
            doWindowBackground=false;drawShadow=false;doCloseButton=false;doCloseX=false;closeOnCancel=page is ISettingsCancelHandler;absorbInputAroundWindow=true;
            preventCameraMotion=page is DevelopmentHtmlSession html&&html.OwnsV107Input;
        }
        public override Vector2 InitialSize => session.Size;
        public override void WindowOnGUI(){
            if(!closed&&session is ISettingsOpeningViewport opening&&opening.TryFitOpening(out var bounds,out bool reopen)){
                if(reopen){
                    var next=StartSession();
                    if(next==null){Close();return;}
                    opening.RetireForViewport(next);
                    session=next;
                }
                windowRect=bounds;
            }
            if(!closed&&session is IAdaptivePageViewport responsive&&
               responsive.TryReadWindowBounds(windowRect,out var fitted))
                windowRect=fitted;
            base.WindowOnGUI();
        }
        public override void DoWindowContents(Rect rect){
            if(!closed&&session.Draw(rect))Close();
        }
        public override void OnCancelKeyPressed(){
            if(session is not ISettingsCancelHandler handler){base.OnCancelKeyPressed();return;}
            if(closed||Event.current?.type==EventType.Used)return;
            Event.current?.Use();
            if(handler.Cancel())Close();
        }
        internal void DisposeSession(){
            if(closed)return;
            closed=true;
            route.Release(this);
            session.DiscardUnappliedAndDispose();
        }
        public override void PreClose(){
            DisposeSession();
            base.PreClose();
        }
    }
}
internal interface ISettingsCancelHandler {
    bool Cancel(); // True requests dismissal of this window; otherwise its focused editor handles the key.
}
internal interface ISettingsOpeningViewport {
    bool TryFitOpening(out Rect bounds,out bool reopen);
    void RetireForViewport(ISettingsPageSession next);
}
internal interface IAdaptivePageViewport {
    bool TryReadWindowBounds(Rect current,out Rect desired);
}
internal interface ISettingsPageSession {
    Vector2 Size{get;}
    bool Draw(Rect content); // true requests close (not Apply)
    void DiscardUnappliedAndDispose();
}
internal sealed class SingleSettingsWindow<TStack,TWindow> where TStack:class where TWindow:class {
    TStack stack;
    TWindow current;
    bool opening;
    internal TWindow CurrentIn(TStack entering,Func<TStack,TWindow,bool> contains)=>
        entering!=null&&ReferenceEquals(entering,stack)&&current!=null&&contains(entering,current)?current:null;
    internal bool IsPresent(TStack entering,Func<TStack,TWindow,bool> contains)=>CurrentIn(entering,contains)!=null;
    internal void Release(TWindow window){
        if(!ReferenceEquals(current,window))return;
        current=null;
        stack=null;
    }
    internal bool Open(TStack entering,Func<TStack,TWindow,bool> contains,Action<TStack,TWindow> add,Func<TWindow> create,Action<TStack,TWindow> retire){
        if(entering is null||opening)return false;
        if(IsPresent(entering,contains))return true;
        opening=true;
        try{
            if(current is {} previous){
                var previousStack=stack;
                Release(previous);
                retire(previousStack,previous);
            }
            var next=create();
            if(next is null)return false;
            stack=entering;
            current=next;
            try{add(entering,next);}
            finally{
                if(ReferenceEquals(current,next)&&!contains(entering,next)){
                    Release(next);
                    retire(entering,next);
                }
            }
            return ReferenceEquals(current,next);
        }finally{opening=false;}
    }
}
