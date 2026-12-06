// Host bindings for the entire selected session Draw path. The live receiver publishes
// a readiness record before queuing its associated frame. The fixture supplies that boundary.
using SettingsPresentation;
using UnityEngine;
namespace UnityEngine {
    public static class GUIUtility {
        public static bool Skew;
        public static Vector2 GUIToScreenPoint(Vector2 p)=>new(p.x+(Skew&&p.x>0?.5f:0),p.y);
    }
    public record struct Color32(byte r,byte g,byte b,byte a);
}
namespace Verse {
    public enum ProgramState { Entry }
    public static class Current { public static ProgramState ProgramState=>ProgramState.Entry; }
    public static class Widgets { public static void DrawBoxSolid(Rect rect,Color32 color){} }
    public static class Messages { public static void Message(string s,object type,bool historical){} }
}
namespace RimWorld { public class MessageTypeDefOf { public static object RejectInput=>null; } }
namespace RatkinSettingsEntryProof {
    static class V107OpeningPoster {
        public static bool Matches(int w,int h,float s,(int,int) v,float dpi)=>false;
        public static double BeatElapsed(double elapsed)=>elapsed;
        public static Rect CloseBounds(Rect area)=>default;
    }
    static class OpeningReveal {
        public static void Apply(byte[] source,byte[] mask,int w,int h,float dpi,double phase){}
    }
    partial class DevelopmentHtmlSession {
        internal class V107SettingsData {
            public string Snapshot()=>"{}";
            public string Apply(string value)=>"{}";
            public void Command(string command){}
            public string CacheState()=>"{}";
        }
        internal class V107NativePhotoMount:Photo { public string[] SceneKeys=>Array.Empty<string>(); }
        sealed record OpeningCommit(uint Sequence,V107StartupSignal Flags);
        OpeningCommit openingCommit;
        public void ReadyCapture(int token){
            openingCommit=new((uint)(sequence+1),V107StartupSignal.SettingsBound|V107StartupSignal.TargetFrame);
            DeliverOpening(token);
        }
        public void Claim(){
            openingClaimed=false;
            ClaimOpening(()=>(new V107SettingsData(),"",null),false);
        }
        Func<(V107SettingsData Data,string Query,V107NativePhotoMount Photo)> openPreparedData;
        Func<string> readSettings,readCacheState;Func<string,string> applySettings;
        Action<string> settingsCommand;
        bool parkedOpening=true,openingActivated,openingProgressClosed,alternatePosterDrawn,posterClosePressed;
        long openRequest,firstRepaint,startupBegun,pipeConnected,firstTexture,openingActivatedAt,openingUploadedAt;
        int openingPaintFrame=-1,openingReported=-1,openingRevision,openingRevealDrawAck,painted,qaPresented;
        long openingRevealDrawnSequence,traceMountedLayout=-1,traceMountedRevision=-1;
        string openingToken;V107StartupGate openingGate;byte[] openingPoster,openingPosterAlternate;
        Action releaseCover,afterDrawProof;Func<bool> coverHoldingPointer;double coverReady=-1;
        bool reducedMotion,coverPainted,reported=true,closeRequested;
        record Aperture(long Layout);
        record PhotoControl(int Revision,Aperture Aperture);
        PhotoControl receivedPhotoControl;long[] qaPresentTicks;(long,long,long)[] qaStages;
        List<(long,long,int)> drawTrace=new();List<(long,int,long,int)> mountTrace=new();
        void SampleCover(long time){}
        void PollCacheState(){}
        bool FirstOpeningFrameExpired(long at,long pipeAt,long now,bool poster)=>false;
    }
}
