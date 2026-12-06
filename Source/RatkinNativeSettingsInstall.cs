using System;
using System.Collections.Generic;
using System.IO;
using HarmonyLib;
using RatkinFacePlaybackTest;
using SettingsPresentation;
using UnityEngine;
using Verse;

namespace RatkinSettingsEntryProof;

// The model adapter is separate from the shared directory renderer.
[StaticConstructorOnStartup]
internal static class RatkinNativeSettingsInstall {
    internal static string LocaleFor(string folder){
        if(folder.Equals("ChineseSimplified",StringComparison.OrdinalIgnoreCase)||
           folder.StartsWith("ChineseSimplified ",StringComparison.OrdinalIgnoreCase))return "zh-CN";
        if(folder.StartsWith("Japanese",StringComparison.OrdinalIgnoreCase))return "ja-JP";
        if(folder.StartsWith("Korean",StringComparison.OrdinalIgnoreCase))return "ko-KR";
        return "en";
    }
    static RatkinNativeSettingsInstall(){
        var owner=LoadedModManager.GetMod<PlaybackMod>();
        if(owner==null)return;
        string assets=Path.Combine(owner.Content.RootDir,"SettingsUiCatalog");
        ConfigureWebSettings(owner);
        SettingsEntryRoute.InstallOptionalVefMenu(owner);
        if(!OfficialSettingsEntryAdapter.Install(new Harmony("rimmod.ratkin.settings.native.compiled"),owner.GetType()))
            Log.Error("[Ratkin settings] Official settings list hook unavailable.");
        // The appearance hook must not prevent the actual settings page from opening.
        try{
            var wordmark=ReadTexture(Path.Combine(assets,"row-wordmark.png"),TextureWrapMode.Clamp);
            var paper=ReadTexture(Path.Combine(assets,"row-paper.png"),TextureWrapMode.Repeat);
            if(!EntryBrandRows.Install(new Harmony("rimmod.ratkin.settings.row.art"),
                                      new Harmony("rimmod.ratkin.loading.row.art"),
                                      owner.GetType(),owner.Content.PackageId,wordmark,paper,ReadWordmarkLevels(assets)))
                Log.Error("[Ratkin settings] Native list styling could not be installed.");
        }catch(Exception error){
            Log.Error("[Ratkin settings] Native list artwork unavailable: "+error.Message);
        }
    }
    static void ConfigureWebSettings(PlaybackMod owner){
        if(!OperatingSystem.IsWindows()) return;
        string web = Path.Combine(owner.Content.RootDir, "SettingsWeb");
        string runtime = Path.Combine(web, "runtime");
        if(!File.Exists(Path.Combine(runtime, "Ratkin.OwnedVisual.Proof.dll")) ||
           !File.Exists(Path.Combine(web, "SettingsDomBridge.js"))){
            Log.Warning("[Ratkin settings] v107 local web assets or renderer unavailable.");
            return;
        }
        V107OpeningViewport CurrentViewport()=>V107OpeningViewport.Capture();
        var content=Path.Combine(web,"settings-preview");
        bool samePagePrewarm=File.Exists(Path.Combine(web,"OpeningHostV107.js"));
        string run=Path.Combine(GenFilePaths.SaveDataFolderPath,"RatkinSettingsWeb");
        DevelopmentHtmlSession PrepareOpening(V107OpeningViewport viewport)=>new(null,null,content,
            Path.Combine(run,"WebView2"),run,viewport.Width,viewport.Height,viewport.Scale,
            options:"?startup=auto&bridge=v107&hostOpening=1&photo=actor",locale:viewport.Locale,
            v107RendererDirectory:runtime,parkedOpening:true);
        if(samePagePrewarm){
            Texture2D icon=null;
            var metadata=ModLister.GetModWithIdentifier(owner.Content.PackageId);
            if(metadata!=null&&File.Exists(Path.Combine(owner.Content.RootDir,"About","ModIcon.png")))icon=metadata.Icon;
            V107OpeningPrewarm.Install(PrepareOpening,icon);
        }
        (V107SettingsData Data,string Query,V107NativePhotoMount Photo) OpenData(){
            var data = owner.OpenV107SettingsData();
            var a = data.Availability();
            var nativePhoto=V107NativePhotoMount.Open(owner);
            string query = "?startup=auto&bridge=v107&face=" + (a.Face ? 1 : 0) +
                "&grip=" + (a.Grip ? 1 : 0) + "&weapons=" + (a.Effects ? 1 : 0) +
                "&presetEffects=1" +
                (ClothingWarmMenu59.AtMenu ? "" : "&context=game") + (nativePhoto!=null ? "&photo=actor" : "");
            return (data,query,nativePhoto);
        }
        SettingsEntryRoute.Configure(()=>{
            var viewport=CurrentViewport();
            if(samePagePrewarm){
                var opening=V107OpeningPrewarm.Take(viewport)??PrepareOpening(viewport);
                opening.ClaimOpening(OpenData,owner is IBookActorFactory);
                return opening;
            }
            var (data,query,nativePhoto)=OpenData();
            try{
                Directory.CreateDirectory(run);
                var session=new DevelopmentHtmlSession(null,null,content,
                    Path.Combine(run,"WebView2"),run,viewport.Width,viewport.Height,viewport.Scale,data.Snapshot,data.Apply,data.Command,
                    query,data.CacheState,viewport.Locale,
                    v107RendererDirectory: runtime,nativePhoto: nativePhoto);
                if(Environment.GetEnvironmentVariable("RATKIN_WGC_FRAME_PIXELS_QA")=="1"){
                    var proof=new WaylithPresentProof(Path.Combine(run,"paired-motion"));
                    session.ConfigurePixelProof((rect,rgba,pw,ph,seq)=>
                        proof.Stage(rect,rgba,pw,ph,true,true,photoState:new[]{seq}),proof.RequestAfterDraw);
                    session.ProbeStartPixels();
                }
                return session;
            }catch{nativePhoto?.Dispose();throw;}
        });
    }
    static Func<float,Texture2D> ReadWordmarkLevels(string assets){
        string folder=Path.Combine(assets,"wordmark-levels");
        int[] sizes=System.Text.Json.JsonSerializer.Deserialize<int[]>(File.ReadAllText(Path.Combine(folder,"levels.json")));
        var ready=new Dictionary<int,Texture2D>();
        return width=>{
            if(width>sizes[^1])return null;
            int best=sizes.MinBy(n=>Math.Abs(width-n));
            if(!ready.TryGetValue(best,out var image))ready[best]=image=ReadTexture(Path.Combine(folder,best+".png"),TextureWrapMode.Clamp);
            return image;
        };
    }
    static Texture2D ReadTexture(string file,TextureWrapMode wrap,bool cpuReadable=false){
        var texture=new Texture2D(2,2,TextureFormat.RGBA32,false);
        if(!ImageConversion.LoadImage(texture,File.ReadAllBytes(file),!cpuReadable)){
            UnityEngine.Object.Destroy(texture);
            throw new InvalidDataException("Invalid settings style artwork: "+Path.GetFileName(file));
        }
        texture.wrapMode=wrap;texture.filterMode=FilterMode.Bilinear;return texture;
    }
}

internal sealed class RatkinNativePage : ISettingsPageSession {
    internal static readonly IReadOnlyDictionary<string,string> SettingIds=new Dictionary<string,string> {
        ["jelly"]="jellyEyes",["jellyAmount"]="jellyEyeIntensity",["emotes"]="animatedOverheadEmotes",
        ["quality"]="highQualityEmoji",["loops"]="overheadEmoteLoops",["limit"]="maxVisibleEmotes",
        ["nonsocial"]="nonSocialReactionFaces",["social"]="socialReactionFaces",["replace"]="replaceNativeInteractionEmotes",
        ["hands"]="dailyHandActions",["grip"]="equipmentGrip",["weapons"]="authoredWeaponModels",
        ["effects"]="weaponEffects",["preset"]="preset",["warm"]="warm",["clear"]="clear"
    };
    readonly BookView book;
    readonly NativeDirectorySession directory;
    readonly NativeCloseGlyph closeGlyph;
    public Vector2 Size=>new(1030,700);
    internal RatkinNativePage(PlaybackMod owner,string assets){
        var lang=LanguageDatabase.activeLanguage?.folderName??"English";
        string locale=RatkinNativeSettingsInstall.LocaleFor(lang);
        string file=Path.Combine(assets,"directory-"+locale+".json");
        var nextClose=new NativeCloseGlyph(Path.Combine(assets,"close-native.json"));
        BookView nextBook=owner.OpenSettingsBook();
        try {
            directory=new NativeDirectorySession(file,null,false,id=>{
                if(!SettingIds.TryGetValue(id,out var setting)||!nextBook.SelectFromDirectory(setting))
                    Log.Error("[Ratkin settings] No binding for "+id);
            },nextBook.NativeBodyFont);
            closeGlyph=nextClose;book=nextBook;
            var tape=closeGlyph.Tape;
            book.TapeGeometry=(tape.Width,tape.Height,tape.Right,tape.Top,tape.Angle,tape.ParentAngle);
            book.CloseGeometry=closeGlyph.Hit;book.TapePainter=closeGlyph.PaintTape;
            book.ShowClose=true;book.HostPointerAllowed=true;
            book.BindDirectory(r=>directory.Draw(r),closeGlyph.Paint);
        } catch {
            directory?.DiscardUnappliedAndDispose();nextClose.Dispose();nextBook.Dispose();throw;
        }
    }
    public bool Draw(Rect content){
        if(Event.current.type==EventType.KeyDown&&Event.current.keyCode==KeyCode.Escape&&GUI.GetNameOfFocusedControl()==string.Empty){
            Event.current.Use();return true;
        }
        book.Draw(content);return book.CloseRequested;
    }
    public void DiscardUnappliedAndDispose(){
        try{directory.DiscardUnappliedAndDispose();}finally{try{closeGlyph.Dispose();}finally{book.Dispose();}}
    }
}
