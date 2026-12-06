global using RatkinFacePlaybackTest;
global using M4 = System.Numerics.Matrix4x4;
global using V3 = System.Numerics.Vector3;
global using UVec = System.Numerics.Vector3;

static class Time { public static int frameCount; public static double realtimeSinceStartupAsDouble; }
record struct Rect;
class Pawn { public int thingIDNumber = 50; }
class PreviewPawnOwner { public readonly Pawn Subject = new(); public void SampleIdle(int tick) {} }
static class ElasticMotion52 { public const bool Enabled = true; }
static class FaceLive47 { public class State {} }
enum BookFeature { Overview, Missing }
record struct Take(BookFeature Feature);
class PortraitPass {
    public float Drawn;
    public float PopupOrigin, PopupExtent;
    public bool Draw(Pawn pawn, FaceLive47.State expression, int tick, float time, int w, int h, float pixel,
                     float amount, Take take, float featureTime, int index, Pawn printSource, UVec direction) {
        Drawn = amount;
        return true;
    }
    public void StartPopup(V3 position) {}
    public void EndPopup() {}
}
class Capture {
    public bool TryDraw(Pawn pawn, Func<Pawn,bool> draw, Func<int,int,bool> copy) => draw(pawn) && copy(0, 0);
}
class Camera { public System.Numerics.Vector4 At(double seconds) => default; }
class Bubbles { public void Draw(float origin, int side, float aspect, float height, float extent, int participants) {} }
partial class SettingsActor {
    double elapsed, previous = -1, featureStart;
    int sampled = -1, front = 1;
    bool claimed = true, closed, visible;
    float apertureAspect = 1;
    (int VisibleBubbles,int Participants,Take Take) scene = (0,1,default);
    readonly Camera camera = new();
    readonly Bubbles bubbles = new();
    readonly Capture capture = new();
    readonly PreviewPawnOwner owner = new();
    readonly PortraitPass pass = new();
    readonly ElasticIdle52 idle = new();
    float delayed;
    void CopyRestPose(int commands, int props, M4 world, ElasticIdle52 motion, float visibility) =>
        delayed = motion.Secondary;
    public (float Main,float Delayed) Frame(double seconds) {
        Time.frameCount++;
        Time.realtimeSinceStartupAsDouble = seconds;
        DrawPlate(default);
        if (!visible || !CaptureSubject(owner, pass, new(), idle, M4.Identity, true, 0, (int)(elapsed*60),
                                        80, 60, 1, 1, false, V3.UnitZ)) throw new Exception("No capture");
        return (pass.Drawn,delayed);
    }
}
