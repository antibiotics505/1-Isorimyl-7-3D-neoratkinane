global using RatkinSettingsPreview;
using RatkinFacePlaybackTest;
using SettingsPresentation;
using UnityEngine;

namespace UnityEngine {
    public readonly record struct Vector2(float x,float y){
        public static float Distance(Vector2 a,Vector2 b)=>MathF.Sqrt((b.x-a.x)*(b.x-a.x)+(b.y-a.y)*(b.y-a.y));
    }
    public readonly record struct Rect(float xMin,float yMin,float width,float height){
        public float xMax=>xMin+width;public float yMax=>yMin+height;public Vector2 position=>new(xMin,yMin);
    }
    static class Mathf {public static int RoundToInt(float n)=>(int)MathF.Round(n);}
    static class GUIUtility {public static Vector2 GUIToScreenPoint(Vector2 p)=>p;}
    static class Time {public static float realtimeSinceStartup;}
    enum ScaleMode {ScaleToFit} enum TextureFormat {RGBA32} enum FilterMode {Bilinear}
    class Object {public static void Destroy(Texture2D t){}}
    class Texture2D(int w,int h,TextureFormat format,bool mip){
        public int width=>w;public int height=>h;public FilterMode filterMode;public byte[] Pixels;
        public void SetPixelData(byte[] data,int mip,int index)=>Pixels=data[..(w*h*4)];
        public void Apply(bool mips,bool discard){}
    }
    static class GUI {
        public static byte[] Shown;
        public static void DrawTexture(Rect r,Texture2D t,ScaleMode m)=>Shown=t.Pixels;
    }
}
namespace Verse {
    static class Log {public static void Warning(string s){}public static void Error(string s){}}
    static class Prefs {public const float UIScale=1;}
}
namespace RatkinFacePlaybackTest {
    internal enum PortraitLook {ChestnutWorker}
    internal enum BookFeature {None,Daily,Grip,Weapon,Effects,Palette,Missing}
    internal readonly record struct BookTake(BookFeature Feature,bool Enabled);
    static class BookBubbles {public const string NativeChitchat="native";}
    public partial class PlaybackMod {
        internal static bool Ready;
        internal static RatkinRenderSettings Preferences=new();
        static readonly object parts=new();
    }
    internal class RatkinRenderSettings {
        internal bool Daily=true,JellyEyes;internal float JellyEyeIntensity;
        internal static float SanitizeJellyIntensity(float n)=>Math.Clamp(n,0,1);
    }
    static class FaceLive47 {public static bool Ready;}
    // Only the terminal 3D renderer is substituted. Pending first frames are valid
    // while it is available; the source controls construction and ownership.
    sealed class SettingsActor(object parts,PortraitLook look):IDisposable {
        internal static int Draws;
        public void Select(BookFraming f,float amount,BookSceneContent content,long revision){}
        public bool TryGetReadySequence(long rev,out long seq){seq=0;return false;}
        public ActorPhotoFrame TakeForPage(PhotoPlane p,long rev)=>null;
        public void DrawPlate(Rect rect){Draws++;}
        public ActorPhotoFrame TakeNew(Rect r,long rev)=>null;
        public void Hide(){} public void Dispose(){}
    }
}
namespace SettingsPresentation {
    sealed class TestPaper {public void Draw(Rect r,bool mode){}}
    internal partial class BookView:IDisposable {
        readonly SettingChapter[] chapters;readonly SettingsDraft draft;readonly PhotoPlayer player;readonly BookActorSlot liveActor;
        Func<string,float,SettingsDraft,(string Scene,float Value)> liveSelection=PlaybackMod.NativePortraitSelection;
        string liveInitialScene="overview";bool supportsOverview=true,previewInitialized;int selectedChapter=-1,selectedIndex=-1;
        float lastValue;SettingRow Selected=>selectedChapter<0?null:chapters[selectedChapter].Entries[selectedIndex];
        readonly string[] yesNo=["off","on"];string T(string k)=>k;float B(bool b)=>b?1:0;void FinishNumber(bool commit){}
        TestPaper livePaper;class Theme {public bool ReducedMotion;}readonly Theme theme=new();
        internal BookView(string manifest){
            var row=ConfigureRow(PlaybackMod.Preferences);chapters=[new("Motion",row)];
            draft=new(chapters,()=>{});player=new(manifest,0);
            liveActor=new(((IBookActorFactory)new PlaybackMod()).OpenActorSource());
        }
        internal bool Live=>liveActor.Active;
        internal bool Missing=>player.Missing;
        public void Dispose(){player.Dispose();liveActor.Dispose();}
    }
}
