using System.Xml; using System.Xml.Linq;
using SettingsPresentation;
using UnityEngine;
using Verse;

namespace RatkinFacePlaybackTest;

public sealed class RatkinRenderSettings : ModSettings {
 public bool UseCartonForMissingApparel = false;
 public bool ShowOriginalOnFitRejection;
 public bool Weapons = true;
 public bool Daily = true;
 public bool Grip = true;
 public bool Effects = true;
 public bool HighQualityEmoji=true; public bool SocialFaces=true, NonSocialFaces=true; public bool Emotes=true, ReplaceNativeEmotes; public int EmoteLoops=2,MaxEmotes=5; public bool JellyEyes = true;
 public float JellyEyeIntensity = 1f;
 internal static float SanitizeJellyIntensity(float v)=>float.IsFinite(v)?Math.Clamp(v,0,1):1f;
 public override void ExposeData() {
  Scribe_Values.Look(ref UseCartonForMissingApparel, "useCartonForMissingApparel", false);
  Scribe_Values.Look(ref ShowOriginalOnFitRejection, "showOriginalOnFitRejection", false);
  Scribe_Values.Look(ref Weapons, "authoredWeaponModels", true);
  Scribe_Values.Look(ref Daily, "dailyHandActions", true);
  Scribe_Values.Look(ref Grip, "equipmentGrip", true);
  Scribe_Values.Look(ref Effects, "weaponEffects", true);
  Scribe_Values.Look(ref NonSocialFaces,"nonSocialReactionFaces",true);
  Scribe_Values.Look(ref SocialFaces, "socialReactionFaces", true);
  Scribe_Values.Look(ref ReplaceNativeEmotes,"replaceNativeInteractionEmotes",false);
  Scribe_Values.Look(ref HighQualityEmoji,"highQualityEmoji",true);
  Scribe_Values.Look(ref MaxEmotes,"maxVisibleEmotes",5);MaxEmotes=Math.Clamp(MaxEmotes,1,12);
  Scribe_Values.Look(ref EmoteLoops,"overheadEmoteLoops",2); EmoteLoops=Math.Clamp(EmoteLoops,1,4);
  Scribe_Values.Look(ref Emotes,"animatedOverheadEmotes",true); Scribe_Values.Look(ref JellyEyes, "jellyEyes", true);
  Scribe_Values.Look(ref JellyEyeIntensity, "jellyEyeIntensity", 1f);
  JellyEyeIntensity=SanitizeJellyIntensity(JellyEyeIntensity);
 }
}

public partial class PlaybackMod {
 internal static RatkinRenderSettings Preferences;
 internal static bool DailyActive, GripActive, EffectsActive;
 public override string SettingsCategory() => "Ratkin3D_SettingsCategory".Translate();
 BookView book;
 public override void DoSettingsWindowContents(Rect rect) {
    if(RatkinSettingsEntryProof.SettingsEntryRoute.HasAuthoredPage){
        var button=new Rect(rect.x,rect.y,Math.Min(rect.width,230f),32f);
        if(Widgets.ButtonText(button,"ModSettings".Translate()))RatkinSettingsEntryProof.SettingsEntryRoute.TryOpen();
        return;
    }
    book??=OpenSettingsBook();
    book.Draw(rect);
 }
 internal bool FinishHostNumber(bool commit)=>book?.FinishHostNumber(commit)==true;
 internal BookView HostedBook => book ??= OpenSettingsBook();
 int hostCloseDepth;
 internal void BeginHostClose(){
    hostCloseDepth++;
    book?.Dispose();
    book=null;
 }
 internal void EndHostClose()=>hostCloseDepth--;
 public override void WriteSettings() { if(hostCloseDepth==0)PersistPreferences(); }
 static Texture2D symbols,paperPrint,bindingPrint,paperRim,portraitMark,coverName,paperCorner,titleInk,tape,closeMark;
 static CoverPrintMount coverMount;
 static bool checkedSkin;
 static void ReadSkin(){
    if(checkedSkin)return;checkedSkin=true;
    Texture2D Art(string leaf){
        var image=ContentFinder<Texture2D>.Get("SettingsCover/"+leaf,false);
        if(image!=null)image.filterMode=FilterMode.Bilinear;
        return image;
    }
    symbols=Art("Symbols");paperPrint=Art("Paper");bindingPrint=Art("Binding");paperRim=Art("PaperRim");portraitMark=Art("PortraitMark");
    coverName=Art("CoverNameStill");paperCorner=Art("PaperCorner");titleInk=Art("TitleInk");tape=Art("Tape");closeMark=Art("CloseMark");coverMount=new CoverPrintMount(Art);
 }
 static readonly Dictionary<string,(Font Heading,Font Body)> coverFonts=new();
 static (Font Heading,Font Body) CoverFonts(){
    var language=LanguageDatabase.activeLanguage?.folderName??"English";
    if(coverFonts.TryGetValue(language,out var fonts))return fonts;
    string[] heading,body;
    if(language.StartsWith("Japanese",StringComparison.OrdinalIgnoreCase)){
        heading=body=new[]{"Yu Gothic","Yu Gothic UI","Meiryo","Noto Sans CJK JP"};
    }else if(language.StartsWith("Korean",StringComparison.OrdinalIgnoreCase)){
        heading=body=new[]{"Malgun Gothic","Noto Sans CJK KR"};
    }else{
        heading=new[]{"Noto Serif CJK SC","SimSun","Songti SC","Georgia"};
        body=new[]{"Noto Sans CJK SC","Microsoft YaHei","PingFang SC","Arial"};
    }
    var h=Font.CreateDynamicFontFromOSFont(heading,24);
    var f=ReferenceEquals(heading,body)?h:Font.CreateDynamicFontFromOSFont(body,18);
    return coverFonts[language]=(h,f);
 }
 [System.Runtime.InteropServices.DllImport("user32.dll",EntryPoint="SystemParametersInfoW")]
 static extern bool UiPreference(uint action,uint param,out int enabled,uint flags);
 static bool ReducedUiMotion()=>OperatingSystem.IsWindows() && UiPreference(0x1042,0,out int animate,0) && animate==0;
 // The clothing-generation owner can supply one real row once its stored preference and paired takes exist.
 static partial void AddClothingPalette(ref SettingChapter[] chapters);
 // Bind these two delegates to R3D-11's one preference. Media identifiers come from its approved manifest.
 static SettingRow NewClothesRow(Func<bool> read,Action<bool> store,Func<float,PhotoShot> shots){
    return new SettingRow("automaticApparelColors","R3D_Book_NewApparel".Translate(),ControlKind.Choice,
        ()=>read()?1:0,v=>store(v!=0),Choices:new string[]{"R3D_Book_Original".Translate(),"R3D_Book_Curated".Translate()},Preview:shots);
 }
 (SettingChapter[] Sections, Action Save) BuildSettingsModel() {
    var p=Preferences;
    static string T(string k)=>("R3D_Book_"+k).Translate();
    static float B(bool b)=>b?1:0;
    string[] yesNo={T("Off"),T("On")};
    bool menu()=>ClothingWarmMenu59.AtMenu;

    SettingRow Toggle(string id,string label,Func<bool> read,Action<bool> write,Func<bool> available=null,bool restart=false,
        Func<float,PhotoShot> clip=null)=>new(id,T(label),ControlKind.Switch,()=>B(read()),v=>write(v!=0),
        Choices:yesNo,Available:available,Restart:restart,Preview:clip);
    PhotoShot Shot(string id,float value)=>new(id+"."+((int)value).ToString(System.Globalization.CultureInfo.InvariantCulture));
    var jellyOff=new PhotoShot("jellyEyes.off","eyes");var jellyOn=new PhotoShot("jellyEyes.on","eyes");
    var jelly=Toggle("jellyEyes","Jelly",()=>p.JellyEyes,v=>p.JellyEyes=v,()=>FaceLive47.Ready,clip:v=>v==0?jellyOff:jellyOn);
    var intensity=new SettingRow("jellyEyeIntensity",T("Intensity"),ControlKind.Step,()=>p.JellyEyeIntensity,
        v=>p.JellyEyeIntensity=RatkinRenderSettings.SanitizeJellyIntensity(v),0,1,.05f,Available:()=>FaceLive47.Ready,
        Suffix:"%",DisplayScale:100);
    bool wasEmotes=p.Emotes,wasHigh=p.HighQualityEmoji;
    void Save(){
        PersistPreferences();
        try {
            if(wasEmotes!=p.Emotes){wasEmotes=p.Emotes;EmoteSession.epoch++;if(p.Emotes)RatkinEmotes.Prepare();}
            if(wasHigh!=p.HighQualityEmoji){wasHigh=p.HighQualityEmoji;RatkinEmotes.ApplyQuality();}
        } catch(Exception error) {
            Log.Error("[Ratkin settings] Saved preferences, but the emote refresh failed: "+error);
        }
    }
    var motion=new[]{
        Toggle("dailyHandActions","Daily",()=>p.Daily,v=>p.Daily=v,restart:true,clip:v=>Shot("dailyHandActions",v)),
        Toggle("equipmentGrip","Grip",()=>p.Grip,v=>p.Grip=v,()=>EquipmentHands.Resolve!=null,true,v=>Shot("equipmentGrip",v)),
        Toggle("authoredWeaponModels","Weapons",()=>p.Weapons,v=>p.Weapons=v,restart:true,clip:v=>Shot("authoredWeaponModels",v)),
        Toggle("weaponEffects","Effects",()=>p.Effects,v=>p.Effects=v,()=>WeaponEquipment59.Enabled,true,v=>Shot("weaponEffects",v))};
    void Preset(SettingsDraft draft,int which){foreach(var row in motion)draft.Set(row.Id,which==1?1:0);}
    int SelectedPreset(SettingsDraft draft){
        bool a=draft.Get(motion[0].Id)!=0,b=draft.Get(motion[1].Id)!=0,c=draft.Get(motion[2].Id)!=0,d=draft.Get(motion[3].Id)!=0;
        return a&&b&&c&&d?1:!a&&!b&&!c&&!d?0:-1;
    }
    string intensityShot(float n)=>"jellyEyeIntensity."+((int)MathF.Round(n*100)).ToString(System.Globalization.CultureInfo.InvariantCulture);
    var sections=new[]{
        new SettingChapter(T("Visual"),jelly,intensity with {DraftPreview=(draft,v)=>draft.Get("jellyEyes")==0?jellyOff:
            Math.Abs(v-1f)<.00001f?jellyOn:new PhotoShot(intensityShot(v))}),
        new SettingChapter(T("Emotes"),
            Toggle("animatedOverheadEmotes","Overhead",()=>p.Emotes,v=>p.Emotes=v,clip:v=>Shot("animatedOverheadEmotes",v)),
            new("highQualityEmoji",T("Quality"),ControlKind.Choice,()=>B(p.HighQualityEmoji),v=>p.HighQualityEmoji=v!=0,
                Choices:new[]{T("Standard"),T("High")},Preview:v=>new PhotoShot(v==0?"highQualityEmoji.0":"highQualityEmoji.1","quality"),Icons:new[]{4,5}),
            new("overheadEmoteLoops",T("Loops"),ControlKind.Step,()=>p.EmoteLoops,v=>p.EmoteLoops=(int)v,1,4,Preview:v=>Shot("overheadEmoteLoops",v)),
            new("maxVisibleEmotes",T("Limit"),ControlKind.Step,()=>p.MaxEmotes,v=>p.MaxEmotes=(int)v,1,12,Preview:v=>Shot("maxVisibleEmotes",v)),
            Toggle("nonSocialReactionFaces","Nonsocial",()=>p.NonSocialFaces,v=>p.NonSocialFaces=v,clip:v=>Shot("nonSocialReactionFaces",v)),
            Toggle("socialReactionFaces","Social",()=>p.SocialFaces,v=>p.SocialFaces=v,clip:v=>Shot("socialReactionFaces",v)),
            Toggle("replaceNativeInteractionEmotes","Replace",()=>p.ReplaceNativeEmotes,v=>p.ReplaceNativeEmotes=v,clip:v=>Shot("replaceNativeInteractionEmotes",v))),
        new SettingChapter(T("Motion"),motion),
        new SettingChapter(T("Runtime"),
            new("preset",T("Preset"),ControlKind.Choice,Choices:new[]{T("Low"),T("Standard")},Choose:Preset,Selection:SelectedPreset,
                Icons:new[]{7,6},Status:null),
             Toggle("hideFailedApparelFit","HideFailedApparelFit",()=>!p.ShowOriginalOnFitRejection,v=>p.ShowOriginalOnFitRejection=!v),
             new("warm",T("Warm"),ControlKind.Command,Available:menu,Invoke:ClothingWarmMenu59.ToggleWarm,
                CommandLabel:()=>ClothingWarmMenu59.IsWarming?T("Cancel"):T("Warm"),Status:ClothingWarmMenu59.BookStatus,Icons:new[]{8},
                CommandIcon:()=>ClothingWarmMenu59.IsWarming?9:8){UnavailableLabel=T("MainMenuOnly")},
            new("clear",T("Clear"),ControlKind.Command,Available:menu,
                Invoke:()=>Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(T("ConfirmClear"),ClothingWarmMenu59.RequestClear)),
                Status:ClothingWarmMenu59.BookStatus,Icons:new[]{10}){UnavailableLabel=T("MainMenuOnly")})};
    AddClothingPalette(ref sections);
    return (sections,Save);
 }
 internal V107SettingsData OpenV107SettingsData(){
    (SettingChapter[] Sections, Action Save) Open(){
        var (sections, save) = BuildSettingsModel();
        if(!sections.SelectMany(chapter=>chapter.Entries).Any(row=>row.Id=="useCartonForMissingApparel")){
            var prefs = Preferences;
            var carton = new SettingRow("useCartonForMissingApparel", "Ratkin3D_MissingApparelMode".Translate(""),
                ControlKind.Choice, ()=>prefs.UseCartonForMissingApparel ? 1 : 0, value=>prefs.UseCartonForMissingApparel=value!=0);
            sections = sections.Append(new SettingChapter("Ratkin3D_SlotApparel".Translate(), carton)).ToArray();
        }
        return (sections, save);
    }
    return new V107SettingsData(Open, ClothingWarmMenu59.RequestClear, ()=>ClothingWarmMenu59.IsWarming);
 }
 internal object OpenEmbeddedSettingsData(){
    var (sections,save)=BuildSettingsModel();
    return new SettingsPresentation.EmbeddedSettingsData(sections,save,RatkinSettingsEntryProof.RatkinNativePage.SettingIds,
        ClothingWarmMenu59.RequestClear,()=>ClothingWarmMenu59.IsWarming);
 }
 internal BookView OpenSettingsBook() {
    var (sections,Save)=BuildSettingsModel();
    static string T(string k)=>("R3D_Book_"+k).Translate();
    string[] yesNo={T("Off"),T("On")};
    var words=new BookWords(T("Title"),T("Undo"),T("Apply"),yesNo[0],yesNo[1],T("Restart"),T("Unavailable"),T("Photo"),T("Custom")){Close="CloseButton".Translate(),DefaultCaption=T("DefaultCaption"),ChangesToApply=T("ChangesToApply"),ChangesToUndo=T("ChangesToUndo")};
    Color C(int r,int g,int b)=>new Color32((byte)r,(byte)g,(byte)b,255);
    ReadSkin();
    var fonts=CoverFonts();
    bool reduced=ReducedUiMotion();
    var skin=new BookTheme(C(237,172,196),C(255,247,244),C(86,36,59),C(120,54,83),C(186,120,149),C(228,140,180),
        symbols,PaperPrint:paperPrint,BindingPrint:bindingPrint,PaperRim:paperRim,ReducedMotion:reduced,HeadingFont:fonts.Heading,
        ControlHover:C(249,227,236),ApplyHover:C(100,40,66),UndoHover:C(250,225,235), FoldSeconds:.305f, ChapterHover:C(133,26,75), ItemHover:C(138,27,74), ChapterInk:C(117,51,78),ChapterType:C(255,248,248),RowPaper:C(255,247,242)){CoverPaper=new CoverPaper(bindingPrint,paperPrint),Mount=coverMount,BodyFont=fonts.Body,TitleMark=portraitMark,TitleMarkInk=C(84,35,56),TitleArtwork=coverName,TitleSweep=reduced?null:new CoverTitleInk(Path.Combine(Pack.RootDir,"SettingsTypography","CoverName.ink.gz")),TitleInk=titleInk,FooterCorner=paperCorner,Tape=tape,SpineEdge=C(125,59,84),PhotoSurface=C(255,253,250),PhotoBorder=C(200,143,168),PhotoFirstShadow=C(222,160,184),PhotoFarShadow=new Color32(163,80,118,104),BadgeBorder=C(186,97,145),BadgeShadow=C(100,56,90),BadgeGlint=C(240,186,210),BadgeDigits=C(254,249,252),
        CloseMark=closeMark,CloseColors=(C(246,208,223),C(191,117,151),C(118,48,79),C(237,171,199),C(231,157,188)),
        ChangeCard=new(C(255,248,246),C(191,120,152),C(220,168,188),C(249,229,237),C(84,35,56),C(117,81,99),C(144,80,106),C(203,138,166))};
    var view=new BookView(sections,Save,skin,words,Path.Combine(Pack.RootDir,"SettingsPreviewCatalog","shots.json"));
    var paperPath=Path.Combine(Pack.RootDir,"SettingsUiCatalog","row-paper.png");
    LivePhotoPaper paper=null;
    if(File.Exists(paperPath)){
        try{paper=new LivePhotoPaper(paperPath);}
        catch(Exception error){Log.Warning("[Ratkin settings] Polaroid paper: "+error.Message);}
    }
    view.BindLivePhoto(((IBookActorFactory)this).OpenActorSource(),"overview",NativePortraitSelection,paper);
    return view;
 }
}

public partial class PlaybackMod {
 const string SettingsPackageId="rimmod.ratkinface.playbacktest";

 static bool OwnsSettings(ModContentPack pack) =>
  string.Equals(pack?.PackageIdPlayerFacing,SettingsPackageId,StringComparison.OrdinalIgnoreCase);

 static string NativeSettingsPath(string config,string folder) =>
  Path.Combine(config,GenText.SanitizeFilename($"Mod_{folder}_{nameof(PlaybackMod)}.xml"));

 static string PortableSettingsPath(string config) =>
  Path.Combine(config,"Ratkin3D",SettingsPackageId+".settings.xml");

 internal RatkinRenderSettings LoadPreferences(ModContentPack pack) {
  if(OwnsSettings(pack)){
   var config=GenFilePaths.ConfigFolderPath;
   var active=NativeSettingsPath(config,pack.FolderName);
   if(!File.Exists(active)){
    var legacy=NativeSettingsPath(config,SettingsPackageId);
    if(!CopySettings(PortableSettingsPath(config),active,false)&&
       !string.Equals(active,legacy,StringComparison.Ordinal))CopySettings(legacy,active,false);
   }
  }
  return GetSettings<RatkinRenderSettings>();
 }

 void PersistPreferences(){
  base.WriteSettings();
  if(!OwnsSettings(Content))return;
  var config=GenFilePaths.ConfigFolderPath;
  CopySettings(NativeSettingsPath(config,Content.FolderName),PortableSettingsPath(config),true);
 }

 static bool CopySettings(string source,string target,bool overwrite){
  if(!File.Exists(source)||(!overwrite&&File.Exists(target)))return false;
  string pending=null;
  try {
   if((File.GetAttributes(source)&FileAttributes.ReparsePoint)!=0)return false;
   using var input=File.OpenRead(source);
   var readerSettings=new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null};
   using(var reader=XmlReader.Create(input,readerSettings)) {
    var root=XDocument.Load(reader).Root;
    if(root?.Name!="SettingsBlock"||root.Elements().Count()!=1||
       (string)root.Element("ModSettings")?.Attribute("Class")!=typeof(RatkinRenderSettings).FullName)return false;
   }
   input.Position=0;
   Directory.CreateDirectory(Path.GetDirectoryName(target));
   var stage=target+"."+Guid.NewGuid().ToString("N")+".ratkin-migration";
   using(var output=new FileStream(stage,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
    pending=stage;
    input.CopyTo(output);
    output.Flush(true);
   }
   File.Move(stage,target,overwrite);
   return true;
  }catch(IOException) when(!overwrite&&File.Exists(target)){
   return false;
  }catch(Exception e) when(e is IOException or UnauthorizedAccessException or XmlException){
   Log.Warning("[Ratkin3D] Could not transfer the package settings: "+e.Message);
   return false;
  }finally{
   if(pending!=null){
    try{File.Delete(pending);}
    catch(Exception e) when(e is IOException or UnauthorizedAccessException){
     Log.Warning("[Ratkin3D] Could not remove an incomplete settings transfer: "+e.Message);
    }
   }
  }
 }
}
