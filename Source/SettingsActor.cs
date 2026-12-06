using System.Collections;
using System.Reflection;
using SettingsPresentation;
using RatkinSettingsPreview;
using UnityEngine;
using UnityStubs.Rendering;
using Verse;
using Waylith.Rendering;
using V2=System.Numerics.Vector2;
using V3=System.Numerics.Vector3;
using V4=System.Numerics.Vector4;
using M4=System.Numerics.Matrix4x4;
using Texture2D=UnityEngine.Texture2D;
using RenderTexture=UnityEngine.RenderTexture;
using UMat=UnityEngine.Material;
using UVec=UnityEngine.Vector3;

namespace RatkinFacePlaybackTest;

// A page chooses a descriptor once. A provider resolves its anchors in model space.
internal readonly record struct BookFraming(float EyeAnchor,float Yaw,float Pitch,float HalfHeight) {
    internal static readonly BookFraming Overview=new(0,12,13,.59f);
    internal static readonly BookFraming RearBubbles=new(.62f,178,38,.51f);
    internal static readonly BookFraming Equipment=new(.22f,32,12,.56f);
    internal static readonly BookFraming Wardrobe=new(.16f,12,11,.59f);
    internal static readonly BookFraming Eyes=new(1,2,5,.122f);
    internal bool Valid=>float.IsFinite(EyeAnchor)&&EyeAnchor>=0&&EyeAnchor<=1&&
        float.IsFinite(Yaw)&&Math.Abs(Yaw)<=360&&float.IsFinite(Pitch)&&Math.Abs(Pitch)<=80&&
        float.IsFinite(HalfHeight)&&HalfHeight>=.045f&&HalfHeight<=1.5f;
    internal V4 Coordinates=>new(Yaw,Pitch,EyeAnchor,HalfHeight);
}
internal interface IBookDirectedActor {
    bool Select(BookFraming frame,float effectAmount,long revision);
}
internal readonly record struct BookSceneContent(int Participants,int VisibleBubbles,int Loops,bool HighQuality,
    string BubbleArt="Reading",BookTake Take=default) {
    internal static readonly BookSceneContent Solo=new(1,0,1,true);
    internal bool Valid=>Participants is >=1 and <=5&&VisibleBubbles is >=0 and <=12&&Loops is >=1 and <=4;
}
internal interface IBookSceneActor : IBookDirectedActor {
    bool Select(BookFraming framing,float effect,BookSceneContent content,long revision);
    bool TryGetReadySequence(long revision,out long sequence);
}
public partial class PlaybackMod : IBookActorFactory {
    IBookActorSource IBookActorFactory.OpenActorSource() => OpenPortrait(PortraitLook.ChestnutWorker);
    internal static IBookActorSource OpenPortrait(PortraitLook look)=>new MenuSource(look);
    static float DefaultJellyAmount=>Preferences?.JellyEyes==true
        ? RatkinRenderSettings.SanitizeJellyIntensity(Preferences.JellyEyeIntensity) : 0f;
    internal static (string Scene,float Value) NativePortraitSelection(string id,float value,SettingsDraft draft)=>id switch {
        null=>("overview",0),
        "jellyEyes"=>("jelly",value!=0?draft.Get("jellyEyeIntensity"):0f),
        "jellyEyeIntensity"=>("jelly",draft.Get("jellyEyes")!=0?value:0f),
        "animatedOverheadEmotes"=>("emotes",value),
        "highQualityEmoji"=>("quality",value),
        "overheadEmoteLoops"=>("loops",value),
        "maxVisibleEmotes"=>("limit",value),
        "nonSocialReactionFaces"=>("nonsocial",value),
        "socialReactionFaces"=>("social",value),
        "replaceNativeInteractionEmotes"=>("replace",value),
        "dailyHandActions"=>("hands",value),
        "equipmentGrip"=>("grip",value),
        "authoredWeaponModels"=>("weapons",value),
        "weaponEffects"=>("effects",value),
        "automaticApparelColors"=>("apparelColor",value),
        "missingApparelModel"=>("missingApparel",value),
        _=>(null,0)
    };
    sealed class MenuSource(PortraitLook look):IBookActorSource,IBookRasterSource,IBookSceneActor,IBookRasterSceneCatalog {
        readonly record struct SceneTarget(BookFraming View,float EyeEffect,BookSceneContent Content);
        static SceneTarget Solo(BookFraming view,float eye=0)=>new(view,eye,BookSceneContent.Solo);
        static SceneTarget Feature(BookFraming view,BookFeature feature,bool enabled,int cast=1)=>
            new(view,0,new BookSceneContent(cast,0,1,true,Take:new BookTake(feature,enabled)));
        static SceneTarget Bubbles(int cast,int visible,int loops,bool high,string art="Reading")=>
            new(BookFraming.RearBubbles,0,new BookSceneContent(cast,visible,loops,high,art));
        static readonly IReadOnlyDictionary<string,Func<float,SceneTarget>> scenes=
            new Dictionary<string,Func<float,SceneTarget>>(StringComparer.Ordinal) {
                ["overview"]=_=>Solo(BookFraming.Overview,DefaultJellyAmount),
                ["jelly"]=value=>Solo(BookFraming.Eyes,Math.Clamp(value,0,1)),
                ["jellyAmount"]=value=>Solo(BookFraming.Eyes,Math.Clamp(value/100,0,1)),
                ["emotes"]=value=>Bubbles(1,value>=.5f?1:0,2,true),
                ["quality"]=value=>Bubbles(1,1,2,value>=.5f),
                ["loops"]=value=>Bubbles(1,1,Math.Clamp((int)value,1,4),true),
                ["limit"]=value=>Bubbles(5,Math.Clamp((int)value,1,12),2,true),
                ["nonsocial"]=value=>Bubbles(1,value>=.5f?1:0,1,true,"Appetite"),
                ["social"]=value=>Bubbles(2,value>=.5f?1:0,1,true,"party_popper"),
                ["replace"]=value=>value>=.5f?Bubbles(2,1,1,true,"Joy"):
                    Bubbles(2,1,1,false,BookBubbles.NativeChitchat),
                ["hands"]=value=>Feature(BookFraming.Wardrobe,BookFeature.Daily,value>=.5f),
                ["grip"]=value=>Feature(BookFraming.Equipment,BookFeature.Grip,value>=.5f),
                ["weapons"]=value=>Feature(BookFraming.Equipment,BookFeature.Weapon,value>=.5f),
                ["effects"]=value=>Feature(BookFraming.Equipment,BookFeature.Effects,value>=.5f),
                ["apparelColor"]=value=>Feature(BookFraming.Wardrobe,BookFeature.Palette,value>=.5f,3),
                ["missingApparel"]=value=>Feature(BookFraming.Wardrobe,BookFeature.Missing,value<.5f)
            };
        static readonly string[] sceneKeys=scenes.Keys.Where(key=>key!="overview").ToArray();
        public IReadOnlyList<string> SceneKeys=>sceneKeys;
        public string InitialRasterScene=>"overview";
        public bool SelectRasterScene(string id,float value,long revision){
            if(id==null||!scenes.TryGetValue(id,out var makeTarget))return Select(id,value,revision);
            var next=makeTarget(value);
            return Select(next.View,next.EyeEffect,next.Content,revision);
        }
        SettingsActor actor;
        BookFraming target;BookSceneContent content;float amount;long ticket=long.MinValue;
        bool owned,ended;
        static bool ActorAvailable=>Ready&&FaceLive47.Ready;
        public bool Select(string id,float value,long revision) {
            if(id=="overview")return Select(BookFraming.Overview,DefaultJellyAmount,revision);
            if(revision<ticket||ended)return false;
            owned=false;ticket=revision;actor?.Hide();return false;
        }
        public bool Select(BookFraming frame,float effectAmount,long revision)=>
            Select(frame,frame==BookFraming.Overview?DefaultJellyAmount:effectAmount,BookSceneContent.Solo,revision);
        public bool Select(BookFraming frame,float effectAmount,BookSceneContent scene,long revision){
            if(ended||!ActorAvailable||!scene.Valid||!frame.Valid||!float.IsFinite(effectAmount)||effectAmount<0||effectAmount>1||revision<ticket)return false;
            if(revision==ticket)return owned&&frame==target&&effectAmount==amount&&scene==content;
            target=frame;amount=effectAmount;content=scene;ticket=revision;owned=true;
            actor?.Select(frame,amount,content,ticket);
            return true;
        }
        public bool TryGetReadySequence(long revision,out long sequence){
            sequence=0;return owned&&!ended&&ticket==revision&&actor!=null&&actor.TryGetReadySequence(revision,out sequence);
        }
        bool EnsureActor() {
            if(ended||!owned||!ActorAvailable)return false;
            if(actor==null){
                actor=new SettingsActor(parts,look);
                actor.Select(target,amount,content,ticket);
            }
            return true;
        }
        public void DrawPlate(Rect rect){if(EnsureActor())actor.DrawPlate(rect);}
        public ActorPhotoFrame TakeForPage(int w,int h,long revision){
            if(w<2||h<2||w>4096||h>3072||revision!=ticket||!EnsureActor())return null;
            return actor.TakeForPage(new PhotoPlane(new(0,0),new(w,0),new(w,h),new(0,h)),revision);
        }
        public ActorPhotoFrame TakeNew(Rect rect,long revision)=>!ended&&owned?actor?.TakeNew(rect,revision):null;
        public void Hide(){owned=false;actor?.Hide();}
        public void Dispose(){
            if(ended)return;
            ended=true;
            var ownedActor=actor;
            actor=null;
            ownedActor?.Dispose();
        }
    }
}

// Consume the loaded race definition through its public, expanded tick sequence.
// No map component, global RNG or TickManager is needed.
internal sealed class BookBlink {
    readonly object[] frames;
    readonly object rest;
    readonly Action<object> apply;
    readonly int min,max;
    readonly System.Random random;
    long first;
    object last;
    internal BookBlink(object[] frames,object rest,int min,int max,int seed,Action<object> apply){
        if(frames.Length==0||min<1||max<min||max==int.MaxValue)throw new InvalidDataException("Invalid private blink");
        this.frames=frames;this.rest=rest;this.apply=apply;this.min=min;this.max=max;
        random=new System.Random(seed);first=Gap();
    }
    int Gap()=>random.Next(min,max+1);
    internal void Sample(long tick){
        while(tick>=first+frames.Length)first+=frames.Length+Gap();
        var current=tick<first?rest:frames[(int)(tick-first)];
        if(ReferenceEquals(current,last))return;
        apply(current);last=current;
    }
    internal static BookBlink Bind(Pawn pawn,object def,Type type,int seed){
        var sequence=((IEnumerable)type.GetMethod("GetSequentialAnimationFrames",Type.EmptyTypes)
            .Invoke(def,null)).Cast<object>().ToArray();
        var controller=FaceSource47.BookLidController(pawn);
        var copies=new Dictionary<object,object>(ReferenceEqualityComparer.Instance);
        object Copy(object original){
            if(!copies.TryGetValue(original,out var copy))copies.Add(original,copy=PreviewPawnOwner.PrivateOpeningFrame(original,controller));
            return copy;
        }
        var frames=sequence.Select(Copy).ToArray();
        var rest=PreviewPawnOwner.PrivateOpeningFrame(sequence[0],controller);
        var frameType=rest.GetType();
        frameType.GetField("browOffset").SetValue(rest,UVec.zero);
        frameType.GetField("lidOffset").SetValue(rest,UVec.zero);
        var mapperType=Type.GetType("FacialAnimation.AnimationFrameMapper, FacialAnimation",true);
        var mapper=Activator.CreateInstance(mapperType,pawn);
        var method=mapperType.GetMethod("ApplyFrame",new[]{frameType,typeof(bool)});
        var arg=System.Linq.Expressions.Expression.Parameter(typeof(object),"frame");
        var call=System.Linq.Expressions.Expression.Call(System.Linq.Expressions.Expression.Constant(mapper),
            method,System.Linq.Expressions.Expression.Convert(arg,frameType),System.Linq.Expressions.Expression.Constant(true));
        var apply=System.Linq.Expressions.Expression.Lambda<Action<object>>(call,arg).Compile();
        return new BookBlink(frames,rest,(int)type.GetField("roopIntervalMin").GetValue(def),
            (int)type.GetField("roopIntervalMax").GetValue(def),seed,apply);
    }
}

internal sealed class SettingsActor : IBookActorSource {
    readonly PreviewPawnOwner owner;
    readonly PawnCommandCapture capture=new();
    readonly ElasticIdle52 idle=new();
    readonly List<MeshDrawCommand> idleDraws=new();
    readonly DrawPropertyArena idleProps=new(1024);
    static readonly int ElasticId=Waylith.Rendering.Shader.PropertyToID("_Elastic52"),
        PartId=Waylith.Rendering.Shader.PropertyToID("_ElasticPart52"),
        ToRootId=Waylith.Rendering.Shader.PropertyToID("_ElasticToRoot52"),
        FromRootId=Waylith.Rendering.Shader.PropertyToID("_ElasticFromRoot52");
    void CopyRestPose(IReadOnlyList<MeshDrawCommand> commands,DrawPropertyArena source,M4 root,
        ElasticIdle52 motion,float visibility){
        if(commands.Count+idleDraws.Count>384)throw new InvalidDataException("Preview command limit");
        var signal=FigureElasticPose52.Signal(motion.Amount,motion.Secondary,float.NaN,1);
        // The capture owns W for its entrance coverage; motion is XYZ.
        float coverage=visibility>=1?1:2+Math.Clamp(visibility,0,1);
        var value=new V4(signal.x,signal.y,signal.z,coverage);
        foreach(var c in commands){
            var old=source.GetProperties(c.PropertyRange);
            if(idleProps.Count+old.Length+4>32768)throw new InvalidDataException("Preview property limit");
            var dest=idleProps.Allocate(old.Length+4,out var range);
            int n=0;
            foreach(var prop in old){
                var id=prop.PropertyId;
                if(id!=ElasticId && id!=PartId && id!=ToRootId && id!=FromRootId)dest[n++]=prop;
            }
            var matrix=default(UnityEngine.Matrix4x4);
            for(int r=0;r<4;r++)for(int col=0;col<4;col++)matrix[r,col]=c.Matrix[r,col];
            var bounds=c.Mesh.Bounds;
            var pose=new FigureElasticPose52(matrix,FigureElasticPose52.PartKind(matrix,
                FigureElasticPose52.Mode(c.Mesh.DebugName),bounds.Min.Y,bounds.Size.Y,false));
            if(!float.IsFinite(pose.FromRoot.m00))throw new InvalidDataException("Singular preview rest transform");
            var kind=pose.Kind;
            dest[n++]=DrawProperty.Vector(ElasticId,value);
            dest[n++]=DrawProperty.Vector(PartId,new V4(kind.x,kind.y,kind.z,kind.w));
            dest[n++]=DrawProperty.Matrix(ToRootId,c.Matrix);
            dest[n++]=DrawProperty.Matrix(FromRootId,UnityEngine.Matrix4x4.ToNumerics(pose.FromRoot));
            idleDraws.Add(new MeshDrawCommand(c.Mesh,c.Material,new DrawPropertyRange(range.Start,n),
                root*c.Matrix,c.SubmeshIndex,c.PassId,c.Instancing,c.RenderQueueOverride,c.Layer,c.Storage));
        }
    }
    readonly PortraitPass pass;
    PreviewPawnOwner cartonPawn;
    PortraitPass cartonPass;
    readonly FaceLive47.State cartonFace=new(){previewAmount=0f};
    readonly ElasticIdle52 cartonIdle=new();

    void EnsureCartonActor(){
        if(cartonPawn!=null)return;
        var model=owner.Subject;
        var appearance=model.story;
        var pawn=new PreviewPawnOwner(model.kindDef,RimWorld.BodyTypeDefOf.Fat,appearance.headType,
            appearance.hairDef,appearance.HairColor,model.apparel.WornApparel[0].def,471);
        try{
            var body=BodyProfile53.Read(pawn.Subject);
            if(!body.Ready||body.Family!="Adult"||body.Shape!="FatChest")
                throw new InvalidOperationException("Missing adult FatChest carton preview profile");
            cartonPass=new PortraitPass(actorRig);
            cartonPawn=pawn;
        }catch{
            pawn.Dispose();
            throw;
        }
    }
    readonly Part[] actorRig;
    readonly Visitor[] visitors=new Visitor[4];
    bool DepartingCast=>scene.Participants==1 && Array.Exists(visitors,guest=>guest!=null);
    BookSceneContent scene=BookSceneContent.Solo; double featureStart;
    readonly Dictionary<string,BookBubbles> sceneBubbles=new(StringComparer.Ordinal);
    BookBubbles BubblesForScene(){
        if(!sceneBubbles.TryGetValue(scene.BubbleArt,out var popup)){
            popup=new BookBubbles(scene.BubbleArt);
            sceneBubbles.Add(scene.BubbleArt,popup);
        }
        return popup;
    }
    BookBubbles bubbles;
    double episodeStart=-1,entryStart=-1;
    bool needsRear;
    long readyTicket=long.MinValue,readySequence;
    readonly FaceLive47.State face=new(){previewAmount=0f};

    readonly ShowcaseStage stage;
    readonly StudioShaders studio;
    readonly float height,front;
    readonly V3 centre;
    readonly ActorImages images=new();
    PrivateActorOrder order;

    long revision;
    double elapsed,previous=-1;
    int sampled=-1;
    ShowcaseCamera camera, aimOffset;
    BookFraming requested=BookFraming.Overview;
    V4 fitRect,rearRect;
    V3 fitCentre,rearCentre;
    bool haveFit,haveGroupFit;
    V4 groupRect;
    V3 groupCentre;
    float ColumnSpacing=>haveFit?MathF.Max((rearRect.Z-rearRect.X)*1.12f,height*.54f):height*.62f;
    float apertureAspect=1f,apertureHeight=1f;
    float castSafetyHalf;
    double castSafetyTime=-1;
    double projectedAt=-1;
    V4 projectedPose;
    V3 projectedAim;
    float projectedHalf;
    // Project only the lead pawn's submitted meshes, once per appearance.
    // Poses use column transforms, as in ShowcaseStage.
    bool MeasureStandingActor(IReadOnlyList<MeshDrawCommand> commands,BookFraming frame,out V4 rect,out V3 midpoint){
        rect=default;midpoint=default;
        float yaw=frame.Yaw*MathF.PI/180f,pitch=frame.Pitch*MathF.PI/180f;
        var dir=new V3(front*MathF.Sin(yaw)*MathF.Cos(pitch),MathF.Sin(pitch),front*MathF.Cos(yaw)*MathF.Cos(pitch));
        var right=V3.Normalize(V3.Cross(V3.UnitY,dir));
        var up=V3.Cross(dir,right);
        var low=new V2(float.PositiveInfinity);var high=new V2(float.NegativeInfinity);
        foreach(var cmd in commands){
            if(bubbles!=null&&bubbles.OwnsMaterial(cmd.Material))continue;
            var bounds=cmd.Mesh.Bounds;
            var transform=M4.Transpose(cmd.Matrix);
            for(int i=0;i<8;i++){
                var corner=new V3((i&1)==0?bounds.Min.X:bounds.Max.X,(i&2)==0?bounds.Min.Y:bounds.Max.Y,(i&4)==0?bounds.Min.Z:bounds.Max.Z);
                var world=V3.Transform(corner,transform)-centre;
                var projected=new V2(V3.Dot(right,world),V3.Dot(up,world));
                low=V2.Min(low,projected);high=V2.Max(high,projected);
            }
        }
        var span=high-low;
        if(!float.IsFinite(low.X+low.Y+high.X+high.Y)||span.X<=0||span.Y<=0)return false;
        midpoint=right*((high.X+low.X)*.5f)+up*((high.Y+low.Y)*.5f);
        rect=new V4(low.X,low.Y,high.X,high.Y);
        return true;
    }
    // End the tail once the fitted paper cannot display its remaining movement.
    // The renderer still limits changes between actor submissions.
    ShowcaseCamera StartCamera(V4 at,double now,bool aim=false)=>new(at,at,at,now,
        aim?new V4(height*.00035f,height*.00035f,height*.00035f,0):new V4(.18f,.12f,.00035f,.0002f));
    void SetFraming(bool first=false,bool castToEyes=false){
        // Keep the current wide orbit while guests leave by the side.
        if(DepartingCast)return;
        // The eye-effect preview retains the same fitted composition as the live cover.
        var framing=requested==BookFraming.Eyes?BookFraming.Overview:requested;
        var coords=framing.Coordinates;
        var offset=V4.Zero;
        bool rearSolo=requested==BookFraming.RearBubbles&&scene.Participants==1;
        if(haveFit&&scene.Participants==1&&(framing==BookFraming.Overview||rearSolo)){
            var rect=rearSolo?rearRect:fitRect;
            var midpoint=rearSolo?rearCentre:fitCentre;
            float x=(rect.Z-rect.X)*.5f/apertureAspect, y=(rect.W-rect.Y)*.5f;
            // Reserve 5% of the frame on each side for motion and outlines, plus two output pixels.
            float safeX=Math.Max(.5f,.90f-4f/Math.Max(8f,apertureAspect*apertureHeight));
            float safeY=Math.Max(.5f,.90f-4f/Math.Max(8f,apertureHeight));
            coords.W=Math.Max(x/safeX,y/safeY)/height;
            // The camera interpolates toward the eye first. Remove that offset so the projected
            // silhouette, including the hem, stays centered at the settled rear target.
            offset=new V4(midpoint-(pass.EyeCentre-centre)*coords.Z,0);
        }
        if(haveFit&&scene.Participants>1){
            // Start moving towards the entire standing cast before visitors enter. Refine once
            // with the actual submitted geometry when everyone has reached a mark.
            float spread=(scene.Participants/2)*ColumnSpacing;
            bool rearGroup=requested==BookFraming.RearBubbles;
            var leadRect=rearGroup?rearRect:fitRect;
            V4 box=haveGroupFit?groupRect:leadRect+new V4(-spread,0,spread,0);
            V3 mid=haveGroupFit?groupCentre:rearGroup?rearCentre:fitCentre;
            float width=apertureAspect*apertureHeight;
            float bubble=BookBubbles.GroupPixels(width,apertureHeight,scene.Participants);
            float top=rearGroup?(.825f*bubble+BookBubbles.GapPixels)/apertureHeight:0;
            float half=MathF.Max((box.Z-box.X)/(2*apertureAspect*.89f),(box.W-box.Y)/(2*MathF.Max(.25f,.89f-top)));
            float yaw=coords.X*MathF.PI/180f,pitch=coords.Y*MathF.PI/180f;
            var dir=new V3(front*MathF.Sin(yaw)*MathF.Cos(pitch),MathF.Sin(pitch),front*MathF.Cos(yaw)*MathF.Cos(pitch));
            var up=V3.Cross(dir,V3.Normalize(V3.Cross(V3.UnitY,dir)));
            coords.W=half/height;
            offset=new V4(mid+up*(half*top)-(pass.EyeCentre-centre)*coords.Z,0);
        }
        if(first){
            camera=StartCamera(coords,elapsed);aimOffset=StartCamera(offset,elapsed,aim:true);
        }else{
            float decay=castToEyes?13f:ShowcaseCamera.DefaultDecay;
            camera.Select(coords,elapsed,decay);aimOffset.Select(offset,elapsed,decay);
        }
    }
    ShowcaseShot shot=ShowcaseShot.FullBody;
    int presentedEngineFrame=-1;
    bool visible,closed,claimed;
    internal SettingsActor(Part[] rig,PortraitLook look){

        actorRig=rig;
        pass=new PortraitPass(rig);
        var bounds=pass.Bounds;
        height=bounds.size.y;front=pass.Front;
        if(height<=0||!float.IsFinite(height)||front==0)throw new InvalidDataException("Invalid full-body bounds");
        centre=new(bounds.center.x,bounds.center.y,bounds.center.z);
        owner=PreviewPawnOwner.FromInstalledProfile(look);
        camera=StartCamera(BookFraming.Overview.Coordinates,0);aimOffset=StartCamera(V4.Zero,0,aim:true);
        studio=new StudioShaders(new[]{"RatkinPlaybackAlpha","RatkinPlaybackSolid","RatkinBodyMotion54","RatkinMouseEar","RatkinHairShared","RatkinCharacterSilhouette","RatkinBodyMotionOutline54","RatkinPlaybackOutline"});
        // FeatureCapture.Prepare starts the accepted clear-day take at local day tick 28750.
        // SunDirAt returns the native daylight direction without changing time or shader globals.
        var sun=IsoRim.R3DMaterials.SunDirAt(28750f/RimWorld.GenDate.TicksPerHour);
        stage=new ShowcaseStage(studio.Resolve,directionToLight:new V3(sun.x,sun.y,sun.z));
    }
    public bool Select(string clip,float value,long ticket)=>clip=="overview"&&Select(BookFraming.Overview,0,BookSceneContent.Solo,ticket);
    internal bool Select(BookFraming target,float amount,BookSceneContent nextScene,long ticket){
        if(closed||!target.Valid||!float.IsFinite(amount)||amount<0||amount>1)return false;
        Advance();
        if(scene.BubbleArt!=nextScene.BubbleArt){
            episodeStart=-1;
            bubbles=null;
        }
        if(scene.VisibleBubbles==0&&nextScene.VisibleBubbles>0||nextScene.VisibleBubbles==0)episodeStart=-1;
        if(scene.Participants!=nextScene.Participants){entryStart=-1;episodeStart=-1;haveGroupFit=false;}
        if(requested!=target)haveGroupFit=false;
        readyTicket=long.MinValue;readySequence=0;
        if(scene.Take!=nextScene.Take)featureStart=elapsed;
        scene=nextScene;
        needsRear=MathF.Cos(target.Yaw*MathF.PI/180f)<-.87f && target.Pitch>=27f;
        requested=target;
        SetFraming();
        face.previewAmount=amount;
        shot=target.EyeAnchor>=.5f?ShowcaseShot.Eyes:ShowcaseShot.FullBody;
        revision=ticket;return visible=claimed=true;
    }
    void Advance(){
        int frame=Time.frameCount;if(sampled==frame)return;
        double now=Time.realtimeSinceStartupAsDouble;
        if(previous>=0)elapsed+=Math.Max(0,now-previous);
        previous=now;sampled=frame;
    }
    public void DrawPlate(Rect aperture){
        if(!claimed||closed)return;
        visible=true;
        Advance();
    }
    static V2 Pixel(float x,float y){
        var p=GUIUtility.GUIToScreenPoint(new UnityEngine.Vector2(x,y));
        return new V2(p.x,p.y)*Prefs.UIScale;
    }
    public ActorPhotoFrame TakeNew(Rect a,long ticket){
        if(!visible||closed||ticket!=revision)return null;
        return TakeForPage(new PhotoPlane(Pixel(a.xMin,a.yMin),Pixel(a.xMax,a.yMin),Pixel(a.xMax,a.yMax),Pixel(a.xMin,a.yMax)),ticket);
    }
    float BoundsUnitsPerPixel(PhotoPlane plane,float halfHeight)=>halfHeight*2/Math.Max(1f,Math.Max(
        V2.Distance(plane.TopLeft,plane.BottomLeft),V2.Distance(plane.TopRight,plane.BottomRight)));
    // Photo sampling is roughly 25 Hz. A late capture must not turn missed
    // samples into one large on-screen orbit, dolly, or aim displacement.
    internal static V4 StepPhotoOrbit(V4 previous,V4 target,float seconds){
        float amount=150f*seconds;
        float yaw=MathF.IEEERemainder(target.X-previous.X,360f);
        return new V4(MathF.Abs(yaw)<=amount?target.X:previous.X+MathF.CopySign(amount,yaw),
            Mathf.MoveTowards(previous.Y,target.Y,90f*seconds),
            Mathf.MoveTowards(previous.Z,target.Z,1.25f*seconds),target.W);
    }
    internal static float StepPhotoHeight(float previous,float target,float seconds){
        float rate=MathF.Exp(1.25f*seconds);
        return Math.Clamp(target,previous/rate,previous*rate);
    }
    static V3 StepPhotoAim(V3 previous,V3 target,float amount){
        var delta=target-previous;
        float distance=delta.Length();
        return distance<=amount?target:previous+delta*(amount/distance);
    }

    internal ActorPhotoFrame TakeForPage(PhotoPlane plane,long ticket){
        if(!visible||closed||ticket!=revision)return null;
        Advance();
        var renderer=CameraTextureRenderer.Current;
        if(renderer==null||!GpuTextureService.IsConfigured)return null;
        if(!plane.TryMap(out _,out _))return null;
        var size=plane.Raster(2f);
        if(size.w<=0||size.h<=0)return null;
        if(Time.frameCount==presentedEngineFrame)return null;
        float apertureWidth=Math.Max(V2.Distance(plane.TopLeft,plane.TopRight),V2.Distance(plane.BottomLeft,plane.BottomRight));
        apertureHeight=Math.Max(V2.Distance(plane.TopLeft,plane.BottomLeft),V2.Distance(plane.TopRight,plane.BottomRight));
        apertureAspect=apertureWidth/apertureHeight;
        if(haveFit)SetFraming();
        bool hasProjection=projectedAt>=0;
        float photoStep=hasProjection?(float)Math.Clamp(elapsed-projectedAt,0,.04):0;
        var targetOrbit=camera.At(elapsed);
        var pose=hasProjection?StepPhotoOrbit(projectedPose,targetOrbit,photoStep):targetOrbit;
        var rawAim=aimOffset.At(elapsed);
        var targetAim=new V3(rawAim.X,rawAim.Y,rawAim.Z);
        var aim=hasProjection?StepPhotoAim(projectedAim,targetAim,height*.85f*photoStep):targetAim;
        float yaw=pose.X*MathF.PI/180f;
        var shotForward=-CameraOffset(pose,front);
        float hh=height*Math.Max(.045f,pose.W);
        if(hasProjection)hh=StepPhotoHeight(projectedHalf,hh,photoStep);
        ActorPhotoFrame next=null;
        int tick=(int)(elapsed*60);
        float pixel=BoundsUnitsPerPixel(plane,hh);
        float displayHeight=Math.Max(V2.Distance(plane.TopLeft,plane.BottomLeft),V2.Distance(plane.TopRight,plane.BottomRight));
        bool rearVisible=MathF.Cos(yaw)<-.87f && pose.Y>=27f;
        // The lead keeps moving with the current camera. Start the arrivals only
        // once the requested group view is looking along their side-to-side path.
        bool canEnter=haveFit && (!needsRear || rearVisible && camera.AtRest && aimOffset.AtRest &&
            pose==targetOrbit && aim==targetAim);
        if(scene.Participants>1 && canEnter && entryStart<0)entryStart=elapsed;
        bool bubbleReady=false,actorsReady=true,castCameraReady=true;
        bool departing=DepartingCast;
        try{
            if(scene.VisibleBubbles>0&&scene.HighQuality&&episodeStart<0){
                bubbles??=BubblesForScene();
                bubbles.PrepareEntrance();
            }
            for(int i=visitors.Length-1;i>=0;i--){
                bool wanted=i+1<scene.Participants;
                var visitor=visitors[i];
                if(visitor==null){
                    if(!wanted)continue;
                    if(!canEnter||entryStart<0||elapsed-entryStart<i*.48){actorsReady=false;continue;}
                    float startX=VisitorStageDistance(i,ColumnSpacing);
                    if(i>=2 && visitors[i-2] is Visitor inner && !inner.RoomForOuter(startX,ColumnSpacing)){
                        actorsReady=false;
                        continue;
                    }
                    visitors[i]=visitor=new Visitor(actorRig,i,height,front,elapsed,startX);
                }
                // The outer guest clears the side before the inner guest follows.
                bool waitForOuter=departing && i<2 && visitors[i+2]!=null;
                visitor.Model=visitor.Advance(elapsed,wanted||waitForOuter,height,front,ColumnSpacing);
                if(!wanted&&visitor.Visibility<=0){
                    visitors[i]=null;visitor.Dispose();continue;
                }
                if(!wanted||!visitor.Arrived)actorsReady=false;
            }
            if(departing&&!DepartingCast)
                SetFraming(castToEyes:requested==BookFraming.Eyes);
            if(actorsReady&&scene.VisibleBubbles>0&&rearVisible){
                bubbles??=BubblesForScene();
                if(episodeStart<0){episodeStart=elapsed;bubbles.BeginEpisode();}
                int age=Math.Max(0,(int)((elapsed-episodeStart)*60));
                bubbleReady=bubbles.PrepareFrame(age,scene.Loops,scene.HighQuality);
            }
            bool cartonScene=scene.Take.Feature==BookFeature.Missing;
            if(cartonScene)EnsureCartonActor();
            if(!CaptureSubject(cartonScene?cartonPawn:owner,cartonScene?cartonPass:pass,
                cartonScene?cartonFace:face,cartonScene?cartonIdle:idle,M4.Identity,true,0,tick,
                size.w,size.h,pixel,displayHeight,bubbleReady&&haveFit,shotForward))return null;
            if(!cartonScene&&!haveFit&&MeasureStandingActor(idleDraws,BookFraming.Overview,out fitRect,out fitCentre)&&
                MeasureStandingActor(idleDraws,BookFraming.RearBubbles,out rearRect,out rearCentre)){
                haveFit=true;
                SetFraming(first:presentedEngineFrame<0);
            }
            for(int i=0;i<visitors.Length;i++){
                var visitor=visitors[i];
                if(visitor==null||visitor.Visibility<=0)continue;
                if(!CaptureSubject(visitor.Owner,visitor.Pass,visitor.Face,visitor.Idle,visitor.Model,visitor.Still,
                    i+1,tick,size.w,size.h,pixel,displayHeight,bubbleReady&&visitor.Arrived,shotForward,visitor.Visibility))return null;
            }
            if(!haveGroupFit&&actorsReady&&scene.Participants>1&&
                MeasureStandingActor(idleDraws,requested,out groupRect,out groupCentre)){
                haveGroupFit=true;SetFraming();
            }
            targetOrbit=camera.At(elapsed);
            pose=hasProjection?StepPhotoOrbit(projectedPose,targetOrbit,photoStep):targetOrbit;
            rawAim=aimOffset.At(elapsed);
            targetAim=new V3(rawAim.X,rawAim.Y,rawAim.Z);
            aim=hasProjection?StepPhotoAim(projectedAim,targetAim,height*.85f*photoStep):targetAim;
            var target=V3.Lerp(centre,pass.EyeCentre,Math.Clamp(pose.Z,0,1))+aim;
            yaw=pose.X*MathF.PI/180f;
            var dir=CameraOffset(pose,front);
            var v=M4.Transpose(M4.CreateLookAt(target+dir*height*2,target,V3.UnitY));
            hh=height*Math.Max(.045f,pose.W);
            // Keep every submitted visitor inside the native target while the standing camera settles.
            float needed=0;
            if(!actorsReady && Array.Exists(visitors,guest=>guest?.Visibility>0) &&
                MeasureStandingActor(idleDraws,new BookFraming(pose.Z,pose.X,pose.Y,pose.W),out var moving,out _)){
                var right=V3.Normalize(V3.Cross(V3.UnitY,dir));
                var up=V3.Cross(dir,right);
                var shift=target-centre;
                needed=CastFitHalfHeight(moving,new V2(V3.Dot(right,shift),V3.Dot(up,shift)),apertureAspect,height*.035f);
            }
            float dt=castSafetyTime<0?0:(float)Math.Max(0,elapsed-castSafetyTime);
            castSafetyTime=elapsed;
            castSafetyHalf=MathF.Max(needed,castSafetyHalf*MathF.Exp(-8*dt));
            float fittedHalf=Math.Max(hh,castSafetyHalf);
            bool castFits=castSafetyHalf<=hh+height*.001f;
            hh=hasProjection?StepPhotoHeight(projectedHalf,fittedHalf,photoStep):fittedHalf;
            castCameraReady=castFits&&hh==fittedHalf;
            float hw=hh*apertureAspect;
            var p=UnityEngine.Matrix4x4.ToNumerics(UnityEngine.Matrix4x4.Ortho(-hw,hw,-hh,hh,.01f,height*5));
            // Waylith's map view and this right-handed LookAt have opposite parity.
            // The installed Ortho already flips Y. Match native front faces in X so
            // baked hand shells and the garment's gl_FrontFacing lining agree.
            p.M11=-p.M11;
            var view=new CameraView(v,p,p*v,-1);
            order??=new PrivateActorOrder(renderer);
            next=BookActorSubmission.Submit(stage,Time.frameCount,elapsed,plane,shot,view,dir,idleDraws,
                idleProps,renderer,ticket,t=>!closed&&visible&&revision==t,images.Copy,order);
        }finally{idleDraws.Clear();idleProps.Clear();}
        if(next!=null){
            projectedPose=pose;projectedAim=aim;projectedHalf=hh;projectedAt=elapsed;
            presentedEngineFrame=Time.frameCount;
            bool contentReady=camera.AtRest && aimOffset.AtRest && pose==targetOrbit && aim==targetAim &&
                castCameraReady && actorsReady && (!needsRear||rearVisible) && (scene.VisibleBubbles==0 ||
                rearVisible&&bubbleReady&&bubbles.SubmittedCount==Math.Min(scene.Participants,scene.VisibleBubbles)&&(!scene.HighQuality||bubbles.IsHigh));
            if(contentReady && readyTicket!=ticket){readyTicket=ticket;readySequence=next.Sequence;}
        }
        return next;
    }
    internal bool TryGetReadySequence(long ticket,out long sequence){
        sequence=readySequence;return !closed&&visible&&readyTicket==ticket&&sequence>0;
    }
    static V3 CameraOffset(V4 pose,float facing){
        float yaw=pose.X*MathF.PI/180f,pitch=pose.Y*MathF.PI/180f;
        return new(facing*MathF.Sin(yaw)*MathF.Cos(pitch),MathF.Sin(pitch),facing*MathF.Cos(yaw)*MathF.Cos(pitch));
    }
    bool CaptureSubject(PreviewPawnOwner subject,PortraitPass picture,FaceLive47.State expression,ElasticIdle52 motion,
        M4 world,bool still,int index,int tick,int w,int h,float pixel,float displayHeight,bool mayShow,V3 shotForward,float visibility=1){
        subject.SampleIdle(tick);
        motion.Sample((float)elapsed,ElasticMotion52.Enabled,still,subject.Subject.thingIDNumber+index*37);
        int side=(index&1)==1?-1:1;
        bool popup=mayShow&&index<scene.VisibleBubbles;
        if(popup){
            var pose=camera.At(elapsed);
            float angle=pose.X*MathF.PI/180f;
            var right=new V3(-front*MathF.Cos(angle),0,front*MathF.Sin(angle));
            var axis=right*side;
            if(scene.Participants>1){
                float pitch=pose.Y*MathF.PI/180f;
                axis=new V3(-front*MathF.Sin(angle)*MathF.Sin(pitch),MathF.Cos(pitch),-front*MathF.Cos(angle)*MathF.Sin(pitch));
            }
            picture.StartPopup(V3.TransformNormal(axis,world));
        }else picture.EndPopup();
        return capture.TryDraw(subject.Subject,pawn=>{
            // Departing visitors keep their ordinary outfits while the private
            // missing-apparel actor takes the lead with its own body and prop.
            var take=index!=0&&scene.Take.Feature==BookFeature.Missing?default:scene.Take;
            var printSource=take.Feature==BookFeature.Missing?owner.Subject:null;
            if(!picture.Draw(pawn,expression,tick,(float)elapsed,w,h,pixel,motion.Amount,
                take,(float)(elapsed-featureStart),index,printSource,new UVec(shotForward.X,shotForward.Y,shotForward.Z)))return false;
            if(popup){
                bubbles.Draw(picture.PopupOrigin,side,apertureAspect,displayHeight,picture.PopupExtent/pixel,scene.Participants);
            }
            return true;
        },(commands,props)=>{
            CopyRestPose(commands,props,world,motion,visibility);
            return true;
        });
    }
    // Visitors take a short step in the stage before reaching, or leaving, their existing standing mark.
    internal static float VisitorStageDistance(int index,float spacing)=>((index>=2?2:1)+.24f)*spacing;
    internal static float StepVisitorVisibility(float current,bool visible,float seconds)=>
        Mathf.MoveTowards(current,visible?1f:0f,Math.Max(0,seconds)/(visible?.20f:.26f));
    internal static float CastFitHalfHeight(V4 bounds,V2 aim,float aspect,float pad)=>
        MathF.Max((MathF.Max(aim.X-bounds.X,bounds.Z-aim.X)+pad)/aspect,
            MathF.Max(aim.Y-bounds.Y,bounds.W-aim.Y)+pad);
    // Retained for the standing-camera baseline probe.
    internal static float VisitorEntryDistance(float halfWidth,float yaw,V3 target,float height,Bounds bounds){
        // Project onto the camera's horizontal axis. Include the pawn's complete
        // yaw envelope about its actual root, so even its leading side starts outside.
        float x=MathF.Max(MathF.Abs(bounds.min.x),MathF.Abs(bounds.max.x));
        float z=MathF.Max(MathF.Abs(bounds.min.z),MathF.Abs(bounds.max.z));
        float radius=MathF.Sqrt(x*x+z*z)+height*.055f;
        float c=MathF.Cos(yaw),s=MathF.Sin(yaw);
        float centreProjection=MathF.Abs(target.X*c-target.Z*s);
        return MathF.Max(2.05f*height,(halfWidth+centreProjection+radius+height*.03f)/MathF.Max(.5f,MathF.Abs(c)));
    }
    sealed class Visitor:IDisposable {
        internal readonly PreviewPawnOwner Owner;
        internal readonly PortraitPass Pass;
        internal readonly FaceLive47.State Face=new(){previewAmount=0f};
        internal readonly ElasticIdle52 Idle=new();
        readonly int side;
        readonly bool secondRow;
        readonly int index;
        internal M4 Model;
        float x,velocity,phase,yaw,visibility;
        internal float Visibility=>visibility*visibility*(3-2*visibility);
        double previous;
        internal bool Still {get;private set;}
        internal bool Arrived {get;private set;}
        internal bool RoomForOuter(float entryDistance,float columnSpacing)=>
            side*velocity<=0 && Math.Abs(x)<=entryDistance-columnSpacing;
        internal Visitor(Part[] rig,int index,float height,float front,double now,float entryDistance){
            this.index=index;
            side=(index&1)==0?-1:1;secondRow=index>=2;
            x=side*entryDistance;yaw=-side*front*90f;previous=now;
            Pass=new PortraitPass(rig);
            Owner=PreviewPawnOwner.FromInstalledProfile(index==0?PortraitLook.MatchedWorker:PortraitLook.ChestnutWorker,743+331*index);
        }
        internal M4 Advance(double now,bool wanted,float height,float front,float columnSpacing){
            float dt=(float)Math.Max(0,now-previous);previous=now;
            visibility=StepVisitorVisibility(visibility,wanted,dt);
            float goal=side*(wanted?(secondRow?2:1)*columnSpacing:VisitorStageDistance(index,columnSpacing));
            float prior=x;
            // Same critically damped solution for entering, leaving and changing direction midway.
            const float decay=3.25f;
            float d=x-goal,b=velocity+decay*d,e=MathF.Exp(-decay*dt);
            x=goal+(d+dt*b)*e;velocity=(velocity-decay*b*dt)*e;
            float gait=Math.Clamp(Math.Abs(velocity)/height,0,1);
            if(dt>0){
                phase+=Math.Min(Math.Abs(x-prior)/.9f*MathF.Tau,.55f);
                float facing=gait>.10f?Math.Sign(velocity)*front*90:0;
                yaw+=MathF.IEEERemainder(facing-yaw,360)*(1-MathF.Exp(-6*dt));
            }
            // Finish before publishing arrival. The same goal then yields the identical root on every frame.
            Arrived=wanted && visibility>=1 && Math.Abs(x-goal)<height*.00025f && gait<.001f && Math.Abs(yaw)<.025f;
            if(Arrived){x=goal;velocity=0;yaw=0;gait=0;}
            Still=gait<.025f;
            // IsoRim People normal standing walk, driven by actual distance travelled.
            float wave=MathF.Sin(phase);
            var pos=new UVec(x,Math.Abs(wave)*.035f*gait,secondRow?front*height*.055f:0);
            var rotation=UnityEngine.Quaternion.AngleAxis(yaw,UVec.up)*UnityEngine.Quaternion.AngleAxis(wave*4.5f*gait,UVec.forward);
            return UnityEngine.Matrix4x4.ToNumerics(UnityEngine.Matrix4x4.TRS(pos,rotation,UVec.one));
        }
        public void Dispose(){
            var cleanup=new ShowcaseCleanup();cleanup.Run("visitor pawn",Owner.Dispose);cleanup.Run("visitor clothing",Pass.Dispose);
            cleanup.ThrowIfFailed();
        }
    }
    void StopVisible(ShowcaseCleanup cleanup, bool closing){
        if(!visible)return;
        visible=false;
        previous=-1;
        sampled=-1;
        castSafetyTime=-1;castSafetyHalf=0;projectedAt=-1;
        var oldOrder=order;

        order=null;

        for(int i=0;i<visitors.Length;i++){
            var guest=visitors[i];visitors[i]=null;if(guest!=null)cleanup.Run("hidden visitor",guest.Dispose);
        }
        readyTicket=long.MinValue;readySequence=0;episodeStart=-1;entryStart=-1;haveGroupFit=false;
        bubbles=null;
        foreach(var popup in sceneBubbles.Values)cleanup.Run("bubble resources",popup.Dispose);
        sceneBubbles.Clear();
        if(oldOrder!=null)cleanup.Run("sort hook",oldOrder.Dispose);
        if(!closing){
            cleanup.Run("stage hide",stage.Hide);
            cleanup.Run("image trim",images.Trim);
        }

    }
    public void Hide(){
        if(!visible)return;
        var cleanup=new ShowcaseCleanup();
        StopVisible(cleanup,false);
        if(cleanup.Error is Exception error)Log.Error("[Ratkin settings] Hide: "+error);
    }
    public void Dispose(){
        if(closed)return;
        closed=true;
        var cleanup=new ShowcaseCleanup();
        StopVisible(cleanup,true);
        for(int i=0;i<visitors.Length;i++){
            var visitor=visitors[i];visitors[i]=null;
            if(visitor!=null)cleanup.Run("visitor",visitor.Dispose);
        }
        cleanup.Run("pawn",owner.Dispose);
        if(cartonPawn!=null)cleanup.Run("carton pawn",cartonPawn.Dispose);
        if(cartonPass!=null)cleanup.Run("carton portrait",cartonPass.Dispose);
        cleanup.Run("garment",pass.Dispose);cleanup.Run("stage",stage.Dispose);
        cleanup.Run("studio",studio.Dispose);
        cleanup.Run("image slots",images.Dispose);
        if(cleanup.Error is Exception error)Log.Error("[Ratkin settings] Close: "+error);
    }
}

// Two independent allocations. A held frame can never be overwritten by an unsuccessful render.
internal sealed class ActorImages : IDisposable {
    readonly Texture2D[] textures=new Texture2D[2];
    readonly bool[] busy=new bool[2], retiring=new bool[2];
    RenderTexture resolved;
    UMat coverageResolve;
    bool closed;
    RenderTexture ResolveCoverage(RenderTexture source){
        if(coverageResolve==null){
            var shader=DefDatabase<ShaderDef>.GetNamedSilentFail("RatkinPhotoCoverageResolve")?.Shader;
            if(shader==null||!shader.isSupported)return source;
            coverageResolve=new UMat(shader);
        }
        int width=source.width/2,height=source.height/2;
        if(resolved==null||resolved.width!=width||resolved.height!=height){
            var next=new RenderTexture(width,height,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear){
                filterMode=UnityEngine.FilterMode.Bilinear,wrapMode=UnityEngine.TextureWrapMode.Clamp,name="Settings portrait resolved coverage"};
            if(!next.Create()){UnityEngine.Object.Destroy(next);return source;}
            ReleaseResolveTarget();
            resolved=next;
        }
        var active=RenderTexture.active;
        try{UnityEngine.Graphics.Blit(source,resolved,coverageResolve);}
        finally{RenderTexture.active=active;}
        return resolved;
    }
    void ReleaseResolveTarget(){
        var retired=resolved;resolved=null;
        if(retired!=null)UnityEngine.Object.Destroy(retired);
    }
    internal ActorPhotoFrame Copy(long ticket,int seq,RenderTexture src){
        if(closed)return null;
        int i=Array.FindIndex(busy,used=>!used);if(i<0)return null;
        src=ResolveCoverage(src);
        var tex=textures[i];
        if(tex==null || tex.width!=src.width || tex.height!=src.height){
            DestroySlot(i);
            textures[i]=tex=new Texture2D(src.width,src.height,TextureFormat.RGBA32,false,true){
                filterMode=UnityEngine.FilterMode.Bilinear,wrapMode=UnityEngine.TextureWrapMode.Clamp};
        }
        var from=src.CoreTexture.GpuResource;
        if(from==null||from.IsDisposed||!tex.EnsureGpuResident())return null;
        var to=tex.GpuTexture;
        if(to==null||to.IsDisposed||from.Format!=to.Format)return null;
        GpuTextureService.CopyTexture(from,src.width,src.height,0,0,0,src.width,src.height,to,0,0,0,false);
        busy[i]=true;return new Lease(this,i,ticket,seq);
    }
    sealed class Lease(ActorImages owner,int index,long ticket,int seq) : ActorPhotoFrame, IReadableActorFrame {
        ActorImages pool=owner;
        internal override long Selection=>ticket;
        internal override long Sequence=>seq;
        public byte[] ReadRgba(out int w,out int h){
            w=h=0;
            if(pool==null||pool.closed||pool.retiring[index]||!pool.busy[index])return null;
            var tex=pool.textures[index];
            if(tex?.GpuTexture==null||tex.GpuTexture.IsDisposed)return null;
            w=tex.width;h=tex.height;
            return GpuTextureService.ReadbackTexture2D(tex.GpuTexture,w,h,4);
        }
        internal override bool Paint(Rect r){
            if(pool==null||pool.closed||pool.retiring[index]||!pool.busy[index])return false;
            GUI.DrawTexture(r,pool.textures[index],ScaleMode.StretchToFill,true);return true;
        }
        public override void Dispose(){
            var owner=pool;
            pool=null;
            if(owner==null)return;
            owner.busy[index]=false;
            if(owner.retiring[index])owner.DestroySlot(index);
        }
    }
    void DestroySlot(int index){
        var tex=textures[index];
        textures[index]=null;
        retiring[index]=false;
        if(tex!=null)UnityEngine.Object.Destroy(tex);
    }
    internal void Trim(){
        var cleanup=new ShowcaseCleanup();
        cleanup.Run("photo coverage target",ReleaseResolveTarget);
        var retired=coverageResolve;coverageResolve=null;
        if(retired!=null)cleanup.Run("photo coverage material",()=>UnityEngine.Object.Destroy(retired));
        for(int i=0;i<textures.Length;i++){
            if(busy[i])retiring[i]=true;
            else if(textures[i]!=null){
                var index=i;
                cleanup.Run("image "+i,()=>DestroySlot(index));
            }
        }
        cleanup.ThrowIfFailed();
    }
    public void Dispose(){
        if(closed)return;
        closed=true;
        Trim();
    }
}

internal sealed class PrivateActorOrder : IDisposable {
    static readonly System.Reflection.MethodInfo prefix=typeof(PrivateActorOrder).GetMethod(nameof(Sort),BindingFlags.Static|BindingFlags.NonPublic);
    [ThreadStatic] static PrivateActorOrder active;
    readonly System.Reflection.MethodInfo record;
    readonly HarmonyLib.Harmony patch=new("ratkin.settings.showcase.sorted");
    readonly ICameraTextureRenderer backend;
    bool installed;
    internal bool Sorted {get;private set;}
    internal PrivateActorOrder(ICameraTextureRenderer renderer){
        backend=renderer;
        var t=renderer.GetType();
        if(t.FullName!="RimWorldWaylith.Rendering.CameraTextureBaker")throw new NotSupportedException(t.FullName);
        record=t.GetMethods(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic)
            .Single(m=>m.Name=="RecordAndSubmit" && m.GetParameters().Length>1 && m.GetParameters()[1].ParameterType==typeof(List<FinalDrawItem>));
        patch.Patch(record,prefix:new HarmonyLib.HarmonyMethod(prefix));installed=true;
    }
    internal Scope Arm(ICameraTextureRenderer renderer){
        if(active!=null || !ReferenceEquals(renderer,backend))throw new InvalidOperationException("Nested or replaced portrait renderer");
        Sorted=false;active=this;return new Scope();
    }
    internal readonly struct Scope:IDisposable {public void Dispose(){active=null;}}
    static void Sort(object __instance,List<FinalDrawItem> __1){
        var owner=active;
        if(owner==null||!ReferenceEquals(owner.backend,__instance))return;
        if(owner.Sorted||__1.Count==0)throw new InvalidDataException("Unexpected portrait pass layout");
        var pass=__1[0].PassId;for(int i=1;i<__1.Count;i++)if(__1[i].PassId!=pass)throw new InvalidDataException("Mixed portrait pass");
        __1.Sort(DrawSortKeyComparer.Instance);owner.Sorted=true;
    }
    public void Dispose(){if(installed){installed=false;patch.Unpatch(record,prefix);}}
}

internal sealed class BookBubbles:IDisposable {
    internal const string NativeChitchat="NativeChitchat";
    const string ChitchatTexture="Things/Mote/SpeechSymbols/Chitchat";
    readonly UnityEngine.Material mat;
    readonly UnityEngine.MaterialPropertyBlock props=new();
    readonly Texture2D standard;
    readonly int row;
    readonly Mesh quad;
    readonly string file;
    const int PauseTicks=45, LookAhead=2, MissingPage=int.MinValue;
    static readonly TaskScheduler Io=new ConcurrentExclusiveSchedulerPair(TaskScheduler.Default,1).ExclusiveScheduler;
    readonly CancellationTokenSource stop=new();
    sealed record Decoded(EmoteFramePack Pack,int Page,byte[][] Rgba);
    Task<Decoded> pending;
    bool hasNativeCell,exactNative,begun; UnityEngine.Vector4 lastCell;
    EmoteFramePack pack;
    readonly Texture2D[] pages=new Texture2D[LookAhead+2];
    readonly int[] numbers={MissingPage,MissingPage,MissingPage,MissingPage};
    int activeSlot=-1;
    bool highFault,closed,draw,requestedHigh;
    int holdAt=-1,heldTicks;
    internal bool IsHigh=>requestedHigh&&!highFault&&exactNative;
    internal void BeginEpisode(){begun=false;holdAt=-1;heldTicks=0;}
    internal int SubmittedCount {get; private set;}
    UnityEngine.Vector4 tile;
    float alpha;
    internal BookBubbles(string art){
        row=art==NativeChitchat?-1:Array.IndexOf(ReactionTable.Names,art);
        if(row<0&&art!=NativeChitchat)throw new InvalidDataException("Unknown portrait popup: "+art);
        file=row<0?null:Path.Combine(PlaybackMod.Pack.RootDir,"EmoteHD",row.ToString("D2")+".rhd");
        standard=ContentFinder<Texture2D>.Get(row<0?ChitchatTexture:"RatkinEmotes/ReactionsStandard",false);
        var contour=ContentFinder<Texture2D>.Get("RatkinEmotes/Contour",false);
        if(standard==null||standard==BaseContent.BadTex||contour==null||contour==BaseContent.BadTex)
            throw new InvalidDataException("Missing portrait popup assets: "+art);
        quad=RatkinEmotes.Frames();
        mat=new UnityEngine.Material(DefDatabase<ShaderDef>.GetNamed("RatkinEmoteBillboard").Shader);
        mat.SetTexture("_Contour",contour);
    }
    void Schedule(int page){
        if(pending!=null||closed||highFault)return;
        var known=pack;var token=stop.Token;var path=file;int index=row,count=ReactionTable.Ends[row].Length;
        pending=Task.Factory.StartNew(()=>{
            token.ThrowIfCancellationRequested();
            var header=known??new EmoteFramePack(path,index,count);
            int actual=page==MissingPage?header.First/4:page;
            var data=header.ReadInto(actual,null);
            token.ThrowIfCancellationRequested();
            return new Decoded(header,actual,data);
        },token,TaskCreationOptions.DenyChildAttach,Io);
        pending.ContinueWith(t=>{_=t.Exception;},CancellationToken.None,TaskContinuationOptions.OnlyOnFaulted,TaskScheduler.Default);
    }
    void Collect(int phase){
        if(pending==null||!pending.IsCompleted)return;
        var done=pending;pending=null;
        if(done.IsFaulted||done.IsCanceled){
            highFault=true;Log.Warning("[Ratkin settings] Private HD reading page unavailable.");return;
        }
        var result=done.GetAwaiter().GetResult();pack=result.Pack;
        // Keep the replay start and the texture currently submitted to the renderer.
        int slot=Array.IndexOf(numbers,MissingPage);
        if(slot<0){
            int first=pack.First/4, anchor=(pack.First+phase)/4;
            int count=(pack.First+ReactionTable.Ends[row].Length-1)/4-first+1;
            int farthest=-1;
            for(int i=0;i<numbers.Length;i++){
                if(i==activeSlot||numbers[i]==first)continue;
                int distance=(numbers[i]-anchor+count)%count;
                if(distance<=farthest)continue;
                slot=i;farthest=distance;
            }
        }
        var texture=pages[slot];
        if(texture==null)pages[slot]=texture=new Texture2D(2,2,TextureFormat.RGBA32,1,false,true);
        NativeEmotePages.BindPixels(texture.CoreTexture,EmoteFramePack.Size,result.Rgba);
        texture.Apply(false,true);texture.filterMode=UnityEngine.FilterMode.Trilinear;texture.wrapMode=UnityEngine.TextureWrapMode.Clamp;
        numbers[slot]=result.Page;
    }
    void Prefetch(int page){
        int first=pack.First/4,last=(pack.First+ReactionTable.Ends[row].Length-1)/4;
        for(int step=1;step<=LookAhead;step++){
            int next=first+(page-first+step)%(last-first+1);
            if(Array.IndexOf(numbers,next)>=0)continue;
            Schedule(next);return;
        }
    }
    internal void PrepareEntrance(){
        if(row<0)return;
        Collect(0);
        if(highFault)return;
        int first=pack==null?MissingPage:pack.First/4;
        if(pack==null||Array.IndexOf(numbers,first)<0)Schedule(first);
        else Prefetch(first);
    }
    bool NativeFrame(int phase,bool allowHold=true){
        exactNative=false;
        Collect(phase);
        if(highFault)return false;
        int frame=pack==null?0:pack.First+phase;
        int needed=pack==null?MissingPage:frame/4;
        int slot=pack==null?-1:Array.IndexOf(numbers,needed);
        if(slot<0){
            Schedule(needed);
            if(!allowHold||!hasNativeCell)return false;
            tile=lastCell;mat.mainTexture=pages[activeSlot];return true;
        }
        activeSlot=slot;
        var cell=pack.Tile(frame,false);
        tile=new(cell.x,cell.y,cell.scale,cell.scale);
        hasNativeCell=true;exactNative=true;lastCell=tile;mat.mainTexture=pages[slot];
        Prefetch(needed);
        return true;
    }
    internal bool PrepareFrame(int tick,int loops,bool high){
        SubmittedCount=0;
        requestedHigh=high;
        exactNative=false;
        if(row<0){
            int badgeAge=tick%150;
            draw=badgeAge<105;
            alpha=Mathf.Clamp01(Math.Min(badgeAge+1,105-badgeAge)/8f);
            tile=new UnityEngine.Vector4(0,0,1,1);
            mat.mainTexture=standard;
            return true;
        }
        if(!begun&&high&&!highFault){
            if(holdAt<0)holdAt=tick;
            if(!NativeFrame(0,allowHold:false)&&!highFault)return false;
            heldTicks=tick-holdAt;
        }
        tick=Math.Max(0,tick-heldTicks);
        long micros=(long)ReactionTable.Ends[row][^1]*loops;
        int total=(int)((micros*60+999999)/1000000);
        int age=tick%(total+PauseTicks);
        int id=RatkinEmotes.FrameAt(row,age,loops);
        draw=id>=0;
        if(!draw)return true;
        float edge=Mathf.Clamp01(Math.Min(age+1,total-age)/8f);alpha=edge*edge*(3-2*edge);
        if(high&&!highFault){
            if(!NativeFrame(RatkinEmotes.PhaseAt(row,age,loops)))return false;
        }else{
            tile=RatkinEmotes.AtlasTile(id);mat.mainTexture=standard;
        }
        begun=true;
        return true;
    }
    internal bool OwnsMaterial(Waylith.Rendering.Material candidate)=>ReferenceEquals(candidate,mat.engineMaterial);
    internal static float GapPixels=>3f*Prefs.UIScale;
    internal static float GroupPixels(float width,float height,int count)=>
        MathF.Min(76f*Prefs.UIScale,MathF.Min(.18f*height,.79f*width/count));
    internal void Draw(UVec anchor,int side,float aspect,float displayHeight,float headExtentPixels,int count){
        if(!draw)return;
        float scale=76f*Prefs.UIScale/Math.Max(1f,displayHeight);
        // Use RatkinEmotes' measured head edge and the native atlas ellipse/padding.
        float offset=headExtentPixels/displayHeight+scale*((124f-56f+45f)/248f);
        props.SetVector("_ScreenScale",new UnityEngine.Vector4(scale*2/aspect,scale*1.65f,
            side*offset*2/aspect,-.44f*scale));
        if(count>1){
            float px=GroupPixels(aspect*displayHeight,displayHeight,count);
            float sy=px/displayHeight;
            // Vulkan viewport Y grows down. Bottom of the billboard clears the actual ear/hair bound.
            props.SetVector("_ScreenScale",new UnityEngine.Vector4(2*sy/aspect,1.65f*sy,0,
                -2*(headExtentPixels+GapPixels)/displayHeight-.825f*sy));
        }
        props.SetVector("_Tile",tile);props.SetFloat("_Opacity",alpha);
        UnityEngine.Graphics.DrawMesh(quad,UnityEngine.Matrix4x4.Translate(anchor),mat,0,null,0,props);
        SubmittedCount++;
    }
    public void Dispose(){
        if(closed)return;closed=true;stop.Cancel();stop.Dispose();pending=null;
        var cleanup=new ShowcaseCleanup();
        foreach(var texture in pages)if(texture!=null)cleanup.Run("popup page",()=>UnityEngine.Object.Destroy(texture));
        cleanup.Run("popup material",()=>UnityEngine.Object.Destroy(mat));cleanup.ThrowIfFailed();
    }
}
