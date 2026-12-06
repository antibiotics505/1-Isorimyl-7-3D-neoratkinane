
using System;
using System.Diagnostics;
using HarmonyLib;
using RimWorld;
using RatkinFacePlaybackTest;
using UnityEngine;
using Verse;

namespace RatkinSettingsEntryProof;

internal readonly record struct V107OpeningViewport(int Width,int Height,float Scale,string Locale,int Device) {
    internal static (int Width,int Height) LogicalSize(int screenWidth,int screenHeight,float scale)=>(
        Math.Clamp(screenWidth-36,1,Math.Min(1004,(int)(2048/scale))),
        Math.Clamp(screenHeight-36,1,Math.Min(744,(int)(1536/scale))));
    internal static V107OpeningViewport Capture(){
        float scale=Math.Clamp(Prefs.UIScale,.5f,3f);
        var size=LogicalSize(UI.screenWidth,UI.screenHeight,scale);
        return new(size.Width,size.Height,scale,RatkinNativeSettingsInstall.LocaleFor(LanguageDatabase.activeLanguage?.folderName??"English"),
            SystemInfo.graphicsDeviceID);
    }
}

internal static class V107OpeningPrewarm {
    static Func<V107OpeningViewport,DevelopmentHtmlSession> prepare;
    static Texture2D icon;
    static DevelopmentHtmlSession parked;
    static V107OpeningViewport generation;
    enum PreparationScope { None, MainMenu, PausedMap }
    static PreparationScope parkedScope;
    static bool attempted;
    static int menuPresentedFrame=-1;
    static long menuPresentedTicks;
    static DateTimeOffset menuPresentedUtc;
    static bool reportMenu,indicatorVisible;
    static int generationNumber;
    static readonly bool TimingQa=GenCommandLine.CommandLineArgPassed("ratkinv107prewarmqa");

    internal static void Install(Func<V107OpeningViewport,DevelopmentHtmlSession> create,Texture2D officialIcon){
        bool enabled=!GenCommandLine.CommandLineArgPassed("ratkinv107noprewarm");
        var menu=AccessTools.Method(typeof(MainMenuDrawer),nameof(MainMenuDrawer.MainMenuOnGUI));
        var entry=AccessTools.Method(typeof(Root_Entry),nameof(Root_Entry.Update));
        var play=AccessTools.Method(typeof(Game),nameof(Game.UpdatePlay));
        if(menu==null||entry==null||play==null)return;
        var harmony=new Harmony("rimmod.ratkin.settings.opening.prewarm");
        prepare=enabled?create:null;icon=officialIcon;
        harmony.Patch(menu,postfix:new HarmonyMethod(typeof(V107OpeningPrewarm),nameof(OnMenuPaint)));
        harmony.Patch(entry,postfix:new HarmonyMethod(typeof(V107OpeningPrewarm),nameof(OnMenuUpdate)));
        harmony.Patch(play,postfix:new HarmonyMethod(typeof(V107OpeningPrewarm),nameof(OnPlayUpdate)));
    }

    static bool MenuIdle=>ClothingWarmMenu59.AtMenu&&!LongEventHandler.ShouldWaitForEvent;
    static PreparationScope UsableScope(){
        if(MenuIdle)return PreparationScope.MainMenu;
        if(Current.ProgramState!=ProgramState.Playing||LongEventHandler.ShouldWaitForEvent||
           Find.CurrentMap==null||Find.TickManager?.Paused!=true)return PreparationScope.None;
        return PreparationScope.PausedMap;
    }

    static void OnMenuPaint(){
        if(Event.current?.type!=EventType.Repaint||!MenuIdle)return;
        if(menuPresentedFrame<0){
            menuPresentedFrame=Time.frameCount;menuPresentedTicks=Stopwatch.GetTimestamp();
            if(TimingQa){menuPresentedUtc=DateTimeOffset.UtcNow;reportMenu=true;}
        }
        if(icon==null||parkedScope!=PreparationScope.MainMenu||parked==null||parked.PreparedOpeningReady||parked.PreparedOpeningFailed||
           generation!=V107OpeningViewport.Capture()||Find.WindowStack.Windows.Count!=0){
            TraceIcon(false);
            return;
        }
        float scale=generation.Scale;
        float Pixel(float value)=>MathF.Round(value*scale)/scale;
        var slot=new Rect(Pixel(UI.screenWidth-68),Pixel(UI.screenHeight-136),Pixel(44),Pixel(44));
        Color color=GUI.color;
        try{GUI.color=Color.white;GUI.DrawTexture(slot,icon,ScaleMode.ScaleToFit,true);}
        finally{GUI.color=color;}
        TraceIcon(true);
    }

    static void TraceIcon(bool visible){
        if(!TimingQa||indicatorVisible==visible)return;
        indicatorVisible=visible;
        Log.Message($"[Ratkin opening QA] indicator={visible} generation={generationNumber} frame={Time.frameCount} tick={Stopwatch.GetTimestamp()}");
    }

    static void OnMenuUpdate(){
        if(reportMenu){reportMenu=false;Log.Message($"[Ratkin opening QA] menuFirstRepaintUtc={menuPresentedUtc:O} frame={menuPresentedFrame} tick={menuPresentedTicks}");}
        if(!MenuIdle){LeaveMenu();return;}
        MaintainPreparation(PreparationScope.MainMenu);
    }

    static void OnPlayUpdate(){
        menuPresentedFrame=-1;menuPresentedTicks=0;
        MaintainPreparation(UsableScope());
    }

    static void MaintainPreparation(PreparationScope scope){
        if(parkedScope!=scope){
            parkedScope=scope;
            if(parked==null)attempted=false;
        }
        if(parked!=null&&parked.PreparedOpeningFailed)RetireParked();
        if(scope==PreparationScope.None||SettingsEntryRoute.IsOpen)return;
        if(prepare==null||(scope==PreparationScope.MainMenu&&
           (menuPresentedFrame<0||Time.frameCount<=menuPresentedFrame)))return;
        var viewport=V107OpeningViewport.Capture();
        if(viewport!=generation){RetireParked();generation=viewport;attempted=false;generationNumber++;}
        if(!attempted){
            attempted=true;
            if(viewport.Width*viewport.Scale<360||viewport.Height*viewport.Scale<320)return;
            try{
                parked=prepare(viewport);
                if(scope==PreparationScope.MainMenu)parked?.MarkMenuPresented(menuPresentedTicks);
                if(TimingQa&&parked!=null)Log.Message($"[Ratkin opening QA] prepared scope={scope} frame={Time.frameCount}");
            }catch(Exception error){Log.Warning("[Ratkin settings] Opening prewarm could not start: "+error.Message);}
        }
        if(parked?.PreparedOpeningFailed==true){RetireParked();return;}
        parked?.UploadPreparedOpening();
    }

    internal static DevelopmentHtmlSession Take(V107OpeningViewport viewport){
        if(parked==null)return null;
        if(viewport!=generation||parked.PreparedOpeningFailed){
            RetireParked();attempted=false;
            return null;
        }
        // The renderer parks after forwarding its authored opening frame.
        // Settings data and actors remain deferred until the claimed frame is visible.
        parked.UploadPreparedOpening();
        if(parked.PreparedOpeningFailed){RetireParked();attempted=false;return null;}
        var ready=parked;parked=null;attempted=false;TraceIcon(false);
        if(TimingQa)Log.Message($"[Ratkin opening QA] adopted scope={parkedScope} ready={ready.PreparedOpeningReady} frame={Time.frameCount}");
        return ready;
    }

    static void RetireParked(){
        var old=parked;parked=null;TraceIcon(false);
        old?.DiscardUnappliedAndDispose();
    }
    static void LeaveMenu(){
        if(menuPresentedFrame<0&&parked==null)return;
        MaintainPreparation(PreparationScope.None);
        menuPresentedFrame=-1;menuPresentedTicks=0;
    }
}
