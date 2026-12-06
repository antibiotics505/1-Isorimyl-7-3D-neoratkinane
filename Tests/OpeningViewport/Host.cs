using System.Reflection;
using SettingsPresentation;
using UnityEngine;
using Verse;
namespace UnityEngine {
    public record struct Vector2(float x,float y){
        public static Vector2 operator -(Vector2 a,Vector2 b)=>new(a.x-b.x,a.y-b.y);
    }
    public record struct Rect(float x,float y,float width,float height){
        public float xMin=>x;public float xMax=>x+width;public float yMin=>y;public float yMax=>y+height;
        public Vector2 position=>new(x,y);
        public bool Contains(Vector2 p)=>p.x>=x&&p.y>=y&&p.x<x+width&&p.y<y+height;
    }
    public class ExitGUIException : Exception {}
    public enum EventType { Repaint,MouseDown,MouseUp,MouseDrag,MouseMove,ScrollWheel,KeyDown,KeyUp,Used }
    public enum KeyCode { Escape=27,Return=13,KeypadEnter=271,Tab=9,Backspace=8,Delete=127,UpArrow=273,
        DownArrow,RightArrow,LeftArrow,Home,End,PageUp,PageDown,A=97,B=98 }
    public class Event { public static Event current=new(); public EventType type; public KeyCode keyCode; public int button; public Vector2 mousePosition,delta; public bool alt,shift,control,command; public char character; public void Use()=>type=EventType.Used; }
    public static class Time { public static double realtimeSinceStartupAsDouble; public static int frameCount; public static float realtimeSinceStartup=>(float)realtimeSinceStartupAsDouble; }
    public enum TextureFormat { RGBA32 }
    public enum FilterMode { Point }
    public enum ScaleMode { StretchToFill, ScaleToFit }
    public struct Color { public static Color white=>default; }
    public class Texture2D(int width,int height,TextureFormat format,bool mipChain) {
        public int width=width,height=height,Token;
        public bool Destroyed;
        public FilterMode filterMode;
        public static readonly List<int> Uploads=new();
        public void SetPixelData(byte[] data,int mip,int source){Token=data[0];Uploads.Add(Token);}
        public void Apply(bool mips,bool discard){}
    }
    public static class Object { public static void Destroy(Texture2D texture){texture.Destroyed=true;} }
    public static class GUI {
        public static Color color;
        public static int RetainedDraws;
        public static List<(int Token,ScaleMode Mode,Rect Slot,bool Fits)> Draws=new();
        public static void DrawTexture(Rect slot,Texture2D surface,ScaleMode fit,bool alpha){
            if(surface.Destroyed)throw new InvalidOperationException("Disposed poster shown");
            var clip=Find.WindowStack.Current.windowRect;
            bool fits=slot.width<=clip.width&&slot.height<=clip.height&&slot.x>=0&&slot.y>=0&&
                      slot.x+slot.width<=UI.screenWidth&&slot.y+slot.height<=UI.screenHeight;
            Draws.Add((surface.Token,fit,slot,fits));
            if(fit==ScaleMode.ScaleToFit)RetainedDraws++;
            if(fit==ScaleMode.ScaleToFit&&(slot.x<0||slot.y<0||slot.x+slot.width>UI.screenWidth||slot.y+slot.height>UI.screenHeight))
                throw new InvalidOperationException("Retained poster clipped by host");
            RatkinSettingsEntryProof.DevelopmentHtmlSession.Visible.Add(surface.Token);
        }
    }
    public static class SystemInfo { public const int graphicsDeviceID=1; }
}
namespace Verse {
    public class ModMetaData { public string PackageIdPlayerFacing; }
    public abstract class Mod { public ModMetaData Content=new();public abstract string SettingsCategory(); }
    public class Language { public string folderName="English"; }
    public static class LanguageDatabase { public static Language activeLanguage=new(); }
    public static class Strings { public static string Translate(this string key)=>key; }
    public class FloatMenuOption(string label,Action callback) { public Action action=>callback; }
    public static class UI { public static int screenWidth,screenHeight; }
    public static class Prefs { public static float UIScale; }
    public class Window {
        public Rect windowRect;
        public bool drawShadow,doWindowBackground,doCloseButton,doCloseX,closeOnCancel,absorbInputAroundWindow,preventCameraMotion;
        public virtual Vector2 InitialSize=>default;
        public virtual void WindowOnGUI()=>DoWindowContents(windowRect);
        public virtual void DoWindowContents(Rect rect){}
        public virtual void OnCancelKeyPressed(){}
        public virtual void PreClose(){}
        public int CloseCalls;
        public void Close(){CloseCalls++;PreClose();Find.WindowStack.TryRemove(this,false);}
    }
    public class WindowStack {
        public Window Current;
        public bool IsOpen(Window w)=>ReferenceEquals(w,Current);
        public void Add(Window w){Current=w;windowInit(w);}
        static void windowInit(Window w){var s=w.InitialSize;w.windowRect=new Rect(0,0,s.x,s.y);}
        public void TryRemove(Window w,bool sound){if(IsOpen(w))Current=null;}
    }
    public static class Find { public static WindowStack WindowStack=new(); }
    public static class Log { public static void Message(string text){} public static void Warning(string text)=>Console.Error.WriteLine(text); }
}
namespace RimWorld { public class Page_ModsConfig : Verse.Window {} }
namespace HarmonyLib {
    public static class AccessTools { public static MethodInfo Method(Type t,string name,Type[] args)=>null; }
    public class HarmonyMethod { public HarmonyMethod(Type type,string name){} }
    public class Harmony { public Harmony(string id){}public void Patch(MethodInfo m,HarmonyMethod postfix){} }
}
namespace RatkinSettingsEntryProof {
    static class RatkinNativeSettingsInstall { internal static string LocaleFor(string raw)=>raw; }
    partial class DevelopmentHtmlSession : ISettingsPageSession,ISettingsCancelHandler,IAdaptivePageViewport {
        internal sealed class ObservedPool {
            readonly ExactFrameBufferPool pool;
            public readonly List<int> Returned=new();
            public ObservedPool(int bytes){pool=new(bytes);}
            public byte[] Rent()=>pool.Rent();
            public void Return(byte[] bytes){pool.Return(bytes);Returned.Add(bytes[0]);}
        }
        internal sealed class ObservedQueue(ObservedPool pool) {
            readonly LatestHtmlFrameQueue queue=new(retire:pool.Return);
            public Action AfterTake;
            public long Begin()=>queue.Begin();
            public void End(long owner)=>queue.End(owner);
            public bool Submit(LatestHtmlFrameQueue.Frame f)=>queue.Submit(f);
            public LatestHtmlFrameQueue.Frame Take(long owner){
                var frame=queue.Take(owner);
                if(frame!=null && AfterTake is {} next){AfterTake=null;next();}
                return frame;
            }
        }
        internal sealed partial class SurfaceEpoch(int revision,int width,int height,float scale) {
            public readonly int Revision=revision,Width=width,Height=height;
            public readonly float Scale=scale;
            public readonly ObservedPool Pool=new(checked(width*height*4));
            public ObservedQueue Frames;
            public long Owner;
            public SurfaceEpoch Start(){
                Frames=new(Pool);Owner=Frames.Begin();return this;
            }
            public int DirectoryFrame(long sequence)=>0;
        }
        sealed record ViewportRequest(int Revision,int Width,int Height,float Scale);
        readonly int width,height;
        readonly float scale;
        bool adaptiveViewportBounds,retainingViewport,probePointer,resizeProof;public bool pointerDown;
        const bool settingsV107=true;
        long inputAvailable;long[] coverDurations;
        string output="";
        Rect paintedRect;Vector2 lastPointer;
        public readonly List<EventType> Routed=new();
        public int NativePhotoUpdates,DirectoryPaints;
        internal class Photo { public void Dispose(){} public void Update(object aperture,int revision,int width,int height){} public int Hides;public void Hide()=>Hides++; }
        Photo nativePhoto=new();
        public int HiddenPhotos=>nativePhoto.Hides;
        int hostW,hostH,observedW,observedH,nextRevision;
        float hostScale,observedScale,measureChangedAt;
#if !LIVE_PIPE && !SLOW_PIPE
        sealed class Pipe { public bool IsConnected=>true;public void Write(byte[] ignored){} }
        readonly Pipe pipe=new();
        readonly Task receiveFrames=new TaskCompletionSource().Task;
#endif
        readonly System.Threading.Channels.Channel<byte[]> outgoing=System.Threading.Channels.Channel.CreateBounded<byte[]>(128);
        int nextViewportRevision,paintedDirectoryFrame=17;
        public List<System.Text.Json.JsonElement> Drain(){
            var packets=new List<System.Text.Json.JsonElement>();
            while(outgoing.Reader.TryRead(out var bytes)){
                using var document=System.Text.Json.JsonDocument.Parse(bytes);
                packets.Add(document.RootElement.Clone());
            }
            return packets;
        }
        void WriteOpenTimings(){}
#if !APPLY_CLOSE
        void HandleSettingsRequests(bool closing=false){}
#endif
        readonly SurfaceEpoch initial;
        bool openingClaimed=true,posterClosePressed;
        public void UseDirectSettingsPage()=>openingClaimed=false;
        const bool ownedChromium=true,ShowResizeProbe=false;
        public long Request=SettingsEntryRoute.OpenRequestTicks;
        long firstPresent,firstPosterPresent;
        bool disposed;
        int browserClose;
        HtmlFramePresenter openingPosterPresenter,retainedPoster;
        SurfaceEpoch displayEpoch,receiveEpoch;
        readonly HtmlFramePresenter presenter=new();
        bool pixelProofActive,hasPaintedRect;
        Func<Rect,int,bool> startupCover;double[] qaUploadMs;string frameTraceRoot,lastFault;
        byte[] openingSource,openingMask;
        long drawnTextureSequence;int nextDirectoryFrame;
        Action<Rect,byte[],int,int,int> stageProof;
        readonly List<(long,long,int,bool)> takeTrace=new();
        ViewportRequest inFlight;
        bool viewportChanging,hostSettling;
        (int Width,int Height,float Scale)? replacementViewport;
        double replacementObservedAt;
        int uploaded,sequence;
        public bool Disposed;
        public int DrawCount;
        public static List<int> Visible=new();
        public bool OwnsV107Input=>true;
        public Vector2 Size=>new(width+36,height+36);
        public DevelopmentHtmlSession(){
            var capture=V107OpeningViewport.Capture();
            (width,height,scale)=(capture.Width,capture.Height,capture.Scale);
            observedW=hostW=UI.screenWidth;observedH=hostH=UI.screenHeight;observedScale=hostScale=scale;
            initial=new SurfaceEpoch(0,(int)Math.Round(width*scale),(int)Math.Round(height*scale),scale).Start();
            receiveEpoch=initial;
        }
        public void PosterWasPainted(int token){
            firstPosterPresent=1;openingPosterPresenter=new HtmlFramePresenter();
            openingPosterPresenter.Present(1,1,1,new byte[]{(byte)token,0,0,255});
            openingPosterPresenter.Draw(new Rect(0,0,1,1),new(new(0,0),new(1,0),new(0,1),new(1,1)));
        }
        bool Submit(SurfaceEpoch epoch,int token){
            var pixels=epoch.Pool.Rent();
            pixels[0]=(byte)token;
            bool submitted=epoch.Frames.Submit(new(epoch.Owner,++sequence,epoch.Width,epoch.Height,pixels));
            if(!submitted)epoch.Pool.Return(pixels);
            return submitted;
        }
        public bool DeliverOpening(int token)=>Submit(initial,token);
        public int InitialReturnsOf(int token)=>initial.Pool.Returned.Count(value=>value==token);
        public void OnNextTake(Action action)=>receiveEpoch.Frames.AfterTake=action;
        public void DeliverResized(int revision,int w,int h,float dpi,int token){
            inFlight=new ViewportRequest(revision,w,h,dpi);
            receiveEpoch.Frames.End(receiveEpoch.Owner);
            receiveEpoch=new SurfaceEpoch(revision,w,h,dpi).Start();
            Submit(receiveEpoch,token);
        }
        public bool UnevenProjection;
        PixelQuad SurfaceQuad(Rect rect,float dpi)=>new(new(0,0),new(rect.width*dpi+(UnevenProjection?.5f:0),0),
            new(0,rect.height*dpi),new(rect.width*dpi,rect.height*dpi));
        // Prewarm can upload to a texture before the window ever paints it.
        public void UploadWhileParked(int token){
            Submit(initial,token);
            var frame=initial.Frames.Take(initial.Owner);
            try{if(presenter.Present(frame.Sequence,frame.Width,frame.Height,frame.Rgba)){displayEpoch=initial;uploaded++;}}
            finally{initial.Pool.Return(frame.Rgba);}
        }
        public bool WroteCloseDiagnostics;
#if !APPLY_CLOSE
        void DisposeSession(bool writeDiagnostics){
            Disposed=disposed=true;WroteCloseDiagnostics=writeDiagnostics;
            receiveEpoch.Frames.End(receiveEpoch.Owner);
            presenter.Dispose();openingPosterPresenter?.Dispose();retainedPoster?.Dispose();
        }
#endif
#if !DIRECT_DISPOSE
        public void DiscardUnappliedAndDispose()=>DisposeSession(writeDiagnostics:true);
#endif
    }
}
