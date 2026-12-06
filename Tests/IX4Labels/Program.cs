using System.Reflection;
using System.Runtime.CompilerServices;

record struct Rect(float x,float y,float width,float height) {
    public float xMin {get=>x;set{width+=x-value;x=value;}}
    public float xMax {get=>x+width;set=>width=value-x;}
    public float yMin=>y;
    public float yMax=>y+height;
    public bool Overlaps(Rect b)=>xMin<b.xMax&&xMax>b.xMin&&yMin<b.yMax&&yMax>b.yMin;
    public static Rect MinMaxRect(float left,float top,float right,float bottom)=>new(left,top,right-left,bottom-top);
}
class Map {}
class Pawn(int id,Map map) {public int thingIDNumber=id; public Map MapHeld=map;}
record struct Vector2(float x,float y);
record struct Vector3(float x,float y,float z){public static Vector3 zero=>default;}
record struct Vector4(float x,float y,float z,float w);
record struct Matrix4x4(float Value) {
    public Vector3 MultiplyPoint3x4(Vector3 p)=>new(150,150,1);
    public static Matrix4x4 operator *(Matrix4x4 a,Matrix4x4 b)=>new(a.Value*b.Value);
}
class MaterialPropertyBlock {
    public float GetFloat(string name)=>1;
    public void SetFloat(string name,float value){}
    public void SetVector(string name,Vector4 value){}
    public void SetTexture(string name,Texture2D texture){}
}
class Texture2D {public CoreTexture CoreTexture=new();}
class CoreTexture {public object GpuResource=new();}
static class Graphics {
    public static int Draws;
    public static void DrawMesh(object mesh,Matrix4x4 model,MaterialPropertyBlock art,int layer,Camera camera,int submesh,MaterialPropertyBlock props)=>Draws++;
}
class Camera {public Rect pixelRect=new(0,0,800,600); public Vector3 WorldToScreenPoint(Vector3 p)=>p; public Matrix4x4 projectionMatrix,worldToCameraMatrix; public object targetTexture;}
static class Find {public static Map CurrentMap;public static Camera Camera=new();}
static class GenUI {public static Rect ExpandedBy(Rect r,float amount)=>new(r.x-amount,r.y-amount,r.width+2*amount,r.height+2*amount);}
static class Time {public static int frameCount=12;}
static class Screen {public const int width=800,height=600;}
static class Prefs {public const float UIScale=1;}
enum EventType {Repaint,Layout}
class Event {public static Event current=new();public EventType type=EventType.Repaint;}
static class Mathf {
    public static float Min(float a,float b)=>Math.Min(a,b);
    public static float Max(float a,float b)=>Math.Max(a,b);
    public static float Clamp(float value,float min,float max)=>Math.Clamp(value,min,max);
    public static float MoveTowards(float a,float b,float step)=>a+Math.Clamp(b-a,-step,step);
}
class Preferences {public bool ReplaceNativeEmotes=true;}
static class PlaybackMod {public static Preferences Preferences=new();}
static class IsoRim {public static class Api {public static bool View3DActive=true;}}
static class NativeEmotePages {
    public static bool Enabled=false;
    public static void Clear(){}
    public static void Pin(Texture2D texture){}
    public static bool TryGet(int row,int phase,int count,out Texture2D texture,out Vector4 tile,bool readyOnly){
        texture=null;tile=default;return false;
    }
}
static class NativeChatReplacement {
    public class Episode {public Pawn Speaker;public int View;}
}
static class RatkinEmotes {public static void BeginHead(object head){}}
static class EmoteBudget {public static void Reset(){} public static void Refresh(){} public static bool Owns(int id)=>true;}
class Bubble(Pawn speaker) {public Pawn Speaker=speaker; public static bool Enabled=true;}

static partial class EmoteComposite {
    static bool Enabled,isoNameplate;
    static Map map;
    static int count,requestsFrame,surfaceFrame,geometryReady,guiFrame,ViewGeneration;
    static object quad;
    static Camera camera;
    static readonly List<object> surfaces=new();
    const int JoyClip=0;
    class Tracker {public NativeChatReplacement.Episode playingNativeChat;public int start;}
    class Face {public Tracker emote=new();}
    class Slot {
        public Face Face;public Texture2D Fallback;public object CarryAnchor;public Rect ScreenRect;
        public int Start,PawnId,Row,Phase,WorldChatFrame=-1;public Vector4 LegacyTile,Scale=new(.2f,.2f,0,0);
        public MaterialPropertyBlock Art=new();public Matrix4x4 Model;
    }
    static bool IsCurrentView(int view)=>view==ViewGeneration&&map!=null&&map==Find.CurrentMap;
    static void ResolvePlacement(Slot slot,Camera src,Vector3 at,float width,float height,Rect visible,List<Rect> labels,
        bool ready,out float x,out float y,out float screenX,out float screenY,out Rect rect){
        x=y=screenX=screenY=0;rect=visible;
    }
    static bool NameplateClear(Rect placed,bool mirrored,Rect viewport,List<Rect> labels)=>true;
    static readonly List<Slot> slots=new();
    static readonly ConditionalWeakTable<Pawn,CarryNameplateAnchor> carryAnchors=new();
    static bool IsApparelReaction(int row)=>false;

    static int failed;
    static readonly Rect nominal=new(100,100,60,14);
    static void Check(string name,bool ok){
        Console.WriteLine($"{(ok?"PASS":"FAIL")} {name}");
        if(!ok)failed++;
    }
    static void Configure(Map current,bool emotes,bool external){
        Time.frameCount+=10;
        // Each group starts with the next new map. No state is cleared by the fixture.
        Find.CurrentMap=current;Enabled=emotes;Bubble.Enabled=external;
        externalBubbleEnabled=typeof(Bubble).GetField(nameof(Bubble.Enabled));
        externalBubblePawn=typeof(Bubble).GetField(nameof(Bubble.Speaker));
        if(emotes){SyncMap(current);requestsFrame=Time.frameCount;count=1;}
    }
    static void Pass(Pawn pawn,Rect at){
        BeginPawnLabels(out var previous);
        try{RecordPawnLabel(pawn,at,1,true);}
        finally{EndPawnLabels(previous);}
    }
    static Rect Shift(Bubble bubble){
        var bounds=nominal;
        ShiftExternalBubble(bubble,ref bounds);
        return bounds;
    }

    static bool NativeChatAfterCapture(Pawn speaker){
        Time.frameCount++;
        requestsFrame=Time.frameCount;count=1;quad=new object();
        var episode=new NativeChatReplacement.Episode{Speaker=speaker,View=ViewGeneration};
        slots.Clear();
        slots.Add(new Slot{PawnId=speaker.thingIDNumber,Face=new Face{emote={playingNativeChat=episode}},Fallback=new Texture2D()});
        int previous=Graphics.Draws;
        return TryDrawNativeChat(episode)&&Graphics.Draws==previous+1;
    }

    public static int Main(){
        foreach(bool emotes in new[]{false,true}){
            string mode=emotes?"paired":"external only";
            var a=new Map();var b=new Map();
            var oldActor=new Pawn(1,a);var actor=new Pawn(2,b);
            var oldBubble=new Bubble(oldActor);var bubble=new Bubble(actor);
            Configure(a,emotes,true);
            Pass(oldActor,nominal);
            Check(mode+" active label moves its own bubble",Shift(oldBubble).y<nominal.y);
            Find.CurrentMap=b;
            Check(mode+" new map before label pass keeps host coordinates",Shift(bubble)==nominal);
            int recorded=externalBubbleRects.Count;
            RecordExternalBubble(oldBubble,true);
            Check(mode+" late old bubble draw cannot publish bounds",externalBubbleRects.Count==recorded);
            BeginPawnLabels(out var previous);
            var actual=nominal;
            ShiftIsoNameplate(actor,ref actual);
            RecordPawnLabel(actor,actual,1,true);
            EndPawnLabels(previous);
            Check(mode+" first nameplate on destination uses its unobstructed row",actual==nominal);
            Check(mode+" captured destination labels exclude departed map",currentPawnLabels.Select(n=>n.Pawn).SequenceEqual(new[]{2}));
            Check(mode+" late speaker from old map cannot shift in new layout",Shift(oldBubble)==nominal);
            if(emotes)SyncMap(b);
            Check(mode+" destination label still constrains the correct speaker",Shift(bubble).y<nominal.y);
            Find.CurrentMap=null;
            Check(mode+" world view before repaint cannot borrow map coordinates",Shift(bubble)==nominal);
        }
        var mapA=new Map();var mapB=new Map();
        Configure(mapA,false,true);
        var aPawn=new Pawn(3,mapA);var bPawn=new Pawn(4,mapB);
        BeginPawnLabels(out var outer);
        RecordPawnLabel(aPawn,nominal,1,true);
        Find.CurrentMap=mapB;
        var bounds=nominal;
        ShiftIsoNameplate(bPawn,ref bounds);
        RecordPawnLabel(bPawn,bounds,1,true);
        EndPawnLabels(outer);
        Check("map switch inside native label callback does not offset destination pawn",bounds==nominal);
        Check("interrupted old pass cannot register a destination label",currentPawnLabels.All(n=>n.Pawn!=4));
        Pass(bPawn,nominal);
        BeginPawnLabels(out outer);
        RecordPawnLabel(aPawn,nominal,1,true);
        EndPawnLabels(outer);
        Check("delayed old pawn on destination callback cannot become an obstacle",currentPawnLabels.All(n=>n.Pawn!=3));
        var original=new Map();var transient=new Map();
        Configure(original,true,true);
        Pass(new Pawn(6,original),nominal);
        Find.CurrentMap=transient;
        BeginPawnLabels(out outer);
        SyncMap(transient);
        Find.CurrentMap=original;
        SyncMap(original);
        RecordPawnLabel(new Pawn(7,original),nominal,1,true);
        EndPawnLabels(outer);
        Check("active capture retains its own map while the view changes twice",currentPawnLabels.All(n=>n.Pawn!=7));
        Find.CurrentMap=transient;
        Pass(new Pawn(8,transient),nominal);
        Find.CurrentMap=original;
        SyncMap(original);
        Check("return to active map discards the intervening map label before GUI",currentPawnLabels.Count==0);
        var speaker=new Pawn(9,original);
        Find.CurrentMap=transient;
        Pass(new Pawn(10,transient),nominal);
        Find.CurrentMap=original;
        Check("native chat defers with previous-frame labels from intervening map",!NativeChatAfterCapture(speaker));
        Pass(speaker,nominal);
        Check("native chat submits with matching previous-frame labels",NativeChatAfterCapture(speaker));
        Configure(new Map(),false,false);
        Check("absent optional layout leaves host bounds untouched",Shift(new Bubble(new Pawn(5,Find.CurrentMap)))==nominal);
        return failed==0?0:1;
    }
}
