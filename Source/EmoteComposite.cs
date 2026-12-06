using HarmonyLib;
using System.Reflection;
using System.Reflection.Emit;
using RimWorld;
using UnityEngine;
using Verse;
namespace RatkinFacePlaybackTest;

internal static class EmoteComposite
{
    const int Size=320, MaxDraws=4096;
    readonly record struct Surface(Mesh Mesh, Matrix4x4 Matrix, Material Ink);
    readonly record struct CompositeInputs(Camera Camera,Matrix4x4 Projection,Matrix4x4 View,Rect Viewport,
        int Width,int Height,float UiScale,int SurfaceFrame,int SurfaceCount);
    static CompositeInputs lastComposite;
    sealed class Slot
    {
        internal RenderTexture Target;
        internal Material Art; internal int WorldChatFrame=-1,RenderedFrame=-1;
        internal Matrix4x4 Model;
        internal Vector4 Scale;
        internal Rect ScreenRect;
        internal CarryNameplateAnchor CarryAnchor;
        internal int Row,Phase; internal Texture2D Fallback; internal Vector4 LegacyTile;
        internal int PawnId, Start; internal FaceLive47.State Face;
    }
    static readonly List<Surface> surfaces=new();
    static readonly List<Slot> slots=new();
    static Mesh quad;
    static Camera camera;
    static Material erase;
    static Map map;
    internal static int ViewGeneration { get; private set; }
    static int requestsFrame=-100, surfaceFrame=-100, guiFrame=-100, geometryReady=-100, count, rendering;
    static int renderingView=-1;
    static bool overflow;
    static Map collectingPawnLabels, pawnLabelMap;
    static readonly List<Rect> pawnLabels=new();
    static int pawnLabelFrame=-1, labelSnapshotFrame=-1;
    static List<(int Pawn,Rect Bounds)> lastPawnLabels=new(), currentPawnLabels=new();
    static readonly List<Rect> worldChatLabels=new();
    static int worldChatLabelFrame=-1;
    static Matrix4x4 pawnLabelProjection;
    static float pawnLabelScale;
    static readonly MaterialPropertyBlock worldChatProperties=new();
    static readonly List<Rect> externalBubbleRects=new();
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<object,ExternalBubblePlacement> externalPlacements=new();
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Pawn,OverlayRow> crowdRows=new();
    static FieldInfo externalBubbleEnabled, externalBubblePawn;
    static int externalDrawFrame=-1, labelPass;

    sealed class OverlayRow { internal float Shift, PreviousShift; internal int Frame=-100; }
    sealed class ExternalBubblePlacement
    {
        internal readonly OverlayRow Row=new();
        internal Rect DrawBounds;
        internal int Pass=-1;
    }
    static readonly HashSet<CarryNameplateAnchor> shiftedLabels=new();
    const int LoadClip=4, JoyClip=0, BlushClip=2, RemovalClip=ReactionTable.InnerRemoval;
    static bool IsApparelReaction(int row)=>row is BlushClip or RemovalClip;
    [ThreadStatic] static bool structural, isoNameplate;

    internal static void Install(Harmony h)
    {
        var floors=AccessTools.TypeByName("IsoRim.Floors");
        h.Patch(AccessTools.Method(typeof(MapDrawLayer),"DrawLayer"),prefix:new HarmonyMethod(typeof(EmoteComposite),nameof(MapScope)){priority=Priority.First},finalizer:new HarmonyMethod(typeof(EmoteComposite),nameof(Leave)));
        h.Patch(AccessTools.Method(floors,"DrawLayer"),prefix:new HarmonyMethod(typeof(EmoteComposite),nameof(FloorScope)),finalizer:new HarmonyMethod(typeof(EmoteComposite),nameof(Leave)));
        h.Patch(AccessTools.Method(floors,"DrawSlab"),prefix:new HarmonyMethod(typeof(EmoteComposite),nameof(SlabScope)),finalizer:new HarmonyMethod(typeof(EmoteComposite),nameof(Leave)));
        h.Patch(AccessTools.Method(typeof(Graphics),"DrawMeshCore"),prefix:new HarmonyMethod(typeof(EmoteComposite),nameof(Capture)));
        h.Patch(AccessTools.Method(typeof(ThingOverlays),nameof(ThingOverlays.ThingOverlaysOnGUI)),
            prefix:new HarmonyMethod(typeof(EmoteComposite),nameof(BeginPawnLabels)),
            finalizer:new HarmonyMethod(typeof(EmoteComposite),nameof(EndPawnLabels)));
        var isoLabelType=AccessTools.TypeByName("IsoRim.PawnLabels");
        var isoLabel=isoLabelType==null?null:AccessTools.Method(isoLabelType,"DrawLabel",new[]{
            typeof(Pawn),typeof(Vector2),typeof(float),typeof(float),typeof(Dictionary<string,string>),
            typeof(GameFont),typeof(bool)});
        if(UniqueRect(isoLabel)!=null)
            h.Patch(isoLabel,
                prefix:new HarmonyMethod(typeof(EmoteComposite),nameof(EnterIsoNameplate)),
                finalizer:new HarmonyMethod(typeof(EmoteComposite),nameof(LeaveIsoNameplate)),
                transpiler:new HarmonyMethod(typeof(EmoteComposite),nameof(AdjustIsoNameplateRect)));
        h.Patch(AccessTools.Method(typeof(GenMapUI),nameof(GenMapUI.DrawPawnLabel),new[]{
            typeof(Pawn),typeof(Rect),typeof(float),typeof(float),typeof(Dictionary<string,string>),
            typeof(GameFont),typeof(bool),typeof(bool)}),
            prefix:new HarmonyMethod(typeof(EmoteComposite),nameof(AdjustPawnLabel)),
            postfix:new HarmonyMethod(typeof(EmoteComposite),nameof(RecordPawnLabel)));
        h.Patch(AccessTools.Method(typeof(MapInterface),"MapInterfaceOnGUI_BeforeMainTabs"),
            postfix:new HarmonyMethod(typeof(EmoteComposite),nameof(Composite)){priority=Priority.Last});
        LongEventHandler.ExecuteWhenFinished(()=>InstallExternalBubbleLayout(h));
        h.Patch(AccessTools.Method(typeof(Root_Entry),nameof(Root_Entry.Start)),prefix:new HarmonyMethod(typeof(EmoteComposite),nameof(Reset)));
        Camera.onPreRender+=Submit;
    }
    static bool Track => Time.frameCount-requestsFrame<=2 && map!=null && map==Find.CurrentMap;
    static bool ExternalBubbleLayout => IsoRim.Api.View3DActive && externalBubbleEnabled?.GetValue(null) is true;

    static void InstallExternalBubbleLayout(Harmony h)
    {
        var bubble=AccessTools.TypeByName("Bubbles.Core.Bubble");
        if(bubble==null)return;
        var draw=AccessTools.Method(bubble,"Draw",new[]{typeof(Vector2),typeof(bool),typeof(float)});
        var active=bubble.Assembly.GetType("Bubbles.Settings")?.GetField("Activated",
            BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic);
        if(draw?.ReturnType!=typeof(bool)||active?.FieldType!=typeof(bool)||UniqueRect(draw)==null)return;
        h.Patch(draw,
            postfix:new HarmonyMethod(typeof(EmoteComposite),nameof(RecordExternalBubble)),
            transpiler:new HarmonyMethod(typeof(EmoteComposite),nameof(AdjustExternalBubbleRect)));
        externalBubbleEnabled=active;
        var speakers=bubble.GetFields(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic)
            .Where(field=>field.FieldType==typeof(Pawn)).Take(2).ToArray();
        externalBubblePawn=speakers.Length==1?speakers[0]:null;
    }

    static LocalVariableInfo UniqueRect(MethodBase method)
    {
        var locals=method?.GetMethodBody()?.LocalVariables;
        if(locals==null)return null;
        var matches=locals.Where(v=>v.LocalType==typeof(Rect)).Take(2).ToArray();
        return matches.Length==1&&matches[0].LocalIndex<=byte.MaxValue?matches[0]:null;
    }

    static IEnumerable<CodeInstruction> AdjustExternalBubbleRect(IEnumerable<CodeInstruction> instructions,MethodBase __originalMethod)
    {
        var code=new List<CodeInstruction>(instructions);
        var rect=UniqueRect(__originalMethod);
        var shift=AccessTools.Method(typeof(EmoteComposite),nameof(ShiftExternalBubble));
        if(rect==null)return code;
        for(int i=0;i+1<code.Count;i++){
            if(code[i].operand is not MethodInfo round||round.Name!="RoundedCeil"||round.ReturnType!=typeof(Rect))continue;
            var store=code[i+1];
            bool isStore=store.opcode==OpCodes.Stloc_0||store.opcode==OpCodes.Stloc_1||
                store.opcode==OpCodes.Stloc_2||store.opcode==OpCodes.Stloc_3||
                store.opcode==OpCodes.Stloc||store.opcode==OpCodes.Stloc_S;
            if(!isStore)continue;
            code.InsertRange(i+2,new[]{
                new CodeInstruction(OpCodes.Ldarg_0),
                new CodeInstruction(OpCodes.Ldloca_S,(byte)rect.LocalIndex),
                new CodeInstruction(OpCodes.Call,shift)
            });
            break;
        }
        return code;
    }

    static void ShiftExternalBubble(object bubble,ref Rect rect)
    {
        int frame=Time.frameCount;
        if(Event.current?.type!=EventType.Repaint||pawnLabelFrame!=frame||pawnLabelMap!=Find.CurrentMap||!ExternalBubbleLayout)return;
        var speaker=externalBubblePawn?.GetValue(bubble) as Pawn;
        if(speaker!=null&&speaker.MapHeld!=pawnLabelMap)return;
        var state=externalPlacements.GetValue(bubble,static _=>new ExternalBubblePlacement());
        float ceiling=float.PositiveInfinity;
        if(speaker!=null){
            foreach(var label in currentPawnLabels)
                if(label.Pawn==speaker.thingIDNumber){
                    // Keep speech above its owner's label as nearby pawns move.
                    ceiling=label.Bounds.yMin-rect.height-2f;
                    break;
                }
        }
        rect.y+=PlaceOverlayRow(rect,state.Row,currentPawnLabels,externalBubbleRects,ceiling);
        state.DrawBounds=rect;
        state.Pass=labelPass;
    }

    static void RecordExternalBubble(object __instance,bool __result)
    {
        if(Event.current?.type!=EventType.Repaint||pawnLabelFrame!=Time.frameCount||pawnLabelMap!=Find.CurrentMap||
           !externalPlacements.TryGetValue(__instance,out var state)||state.Pass!=labelPass)return;
        state.Pass=-1;
        if(!__result)return;
        var bounds=GenUI.ExpandedBy(state.DrawBounds,2f);
        externalBubbleRects.Add(bounds);
        pawnLabels.Add(bounds);
        externalDrawFrame=Time.frameCount;
    }

    static float PlaceOverlayRow(Rect rect,OverlayRow state,IReadOnlyList<(int Pawn,Rect Bounds)> names,IReadOnlyList<Rect> text,float ceiling=float.PositiveInfinity)
    {
        const float gap=2f, ease=1.5f;
        int frame=Time.frameCount;
        if(state.Frame!=frame){
            state.PreviousShift=frame-state.Frame==1?state.Shift:0f;
            state.Frame=frame;
        }
        float preferred=Mathf.Min(ceiling,rect.y+Mathf.MoveTowards(state.PreviousShift,0f,ease));
        float above=preferred,below=preferred;
        int nameCount=names.Count,total=nameCount+(text?.Count??0);
        for(int i=0;i<total;){
            var obstacle=i<nameCount?names[i].Bounds:text[i-nameCount];
            if(rect.xMin>=obstacle.xMax+gap||rect.xMax<=obstacle.xMin-gap){i++;continue;}
            float lower=obstacle.yMin-rect.height-gap,upper=obstacle.yMax+gap;
            if(above>lower&&above<upper){above=lower;i=0;}
            else if(below>lower&&below<upper){below=upper;i=0;}
            else i++;
        }
        float viewHeight=Screen.height/Prefs.UIScale;
        if(above>=0f&&(below>ceiling||below+rect.height>viewHeight||preferred-above<=below-preferred))preferred=above;
        else if(below+rect.height<=viewHeight)preferred=below;
        state.Shift=preferred-rect.y;
        return state.Shift;
    }
    static bool Layer(MapDrawLayer layer) => layer is SectionLayer_Terrain || layer.GetType().Name is "SectionLayer_IsoRimWalls" or "SectionLayer_IsoRimRoofs";
    static void Enter(bool value,out bool previous)
    {
        previous=structural;
        structural=value;
        if(!value)return;
        int f=Time.frameCount;
        if(surfaceFrame!=f){surfaces.Clear();overflow=false;surfaceFrame=f;}
        geometryReady=f;
    }
    static void MapScope(MapDrawLayer __instance,out bool __state)=>Enter(Track && Layer(__instance),out __state);
    static void FloorScope(SectionLayer __0,out bool __state)=>Enter(Track && Layer(__0),out __state);
    static void SlabScope(out bool __state)=>Enter(Track,out __state);
    static void Leave(bool __state)=>structural=__state;
    static void Capture(Mesh __0,Matrix4x4 __1,Material __2)
    {
        if(!structural || __0==null || __2==null)return;
        if(__2.shader?.name is not ("IsoRimSolid" or "IsoRimSolidTex" or "TerrainHard"))return;
        if(surfaces.Count>=MaxDraws){overflow=true;return;}
        surfaces.Add(new Surface(__0,__1,__2));
    }

    static bool Enabled => PlaybackMod.Enabled && PlaybackMod.Preferences?.Emotes==true;

    static void SyncMap(Map current)
    {
        SyncLabelMap(current);
        if(map==current)return;
        if(camera!=null)camera.targetTexture=null;
        ChangeMap(current);
    }

    internal static void Prepare(Map current,Material source){
        if(current==null || !Enabled){if(map!=null)Reset();return;}
        SyncMap(current);
        int capacity=Math.Clamp(PlaybackMod.Preferences.MaxEmotes,1,12);
        if(slots.Count==capacity)return;
        if(slots.Count>capacity){
            // Keep each surviving ticket with its rendered texture, including during a second repaint.
            EmoteBudget.Refresh();
            int kept=0;
            for(int i=0;i<count;i++){
                if(!EmoteBudget.Owns(slots[i].PawnId))continue;
                (slots[kept],slots[i])=(slots[i],slots[kept]);
                kept++;
            }
            count=kept;
            ReleaseSlotsFrom(capacity);
            return;
        }
        if(camera==null){
            camera=new GameObject("Ratkin emote depth camera").AddComponent<Camera>();camera.enabled=false;
            erase=new Material(DefDatabase<ShaderDef>.GetNamed("EmoteCompositeClear").Shader);
        }
        while(slots.Count<capacity){
            var target=new RenderTexture(Size,Size,24,RenderTextureFormat.ARGB32);
            target.Create();slots.Add(new Slot{Target=target,Art=new Material(source)});
        }
    }
    internal static bool IsCurrentView(int generation) =>
        generation==ViewGeneration && map!=null && map==Find.CurrentMap;

    internal static void Queue(Pawn pawn,FaceLive47.State face,Mesh mesh,Matrix4x4 model,Material source,MaterialPropertyBlock props,int phase,Texture2D fallback,int generation)
    {
        if(!IsCurrentView(generation) || map!=pawn.Map || camera==null || slots.Count==0)return;
        int f=Time.frameCount;
        if(f!=requestsFrame){count=0;requestsFrame=f;}
        int index=0;
        while(index<count && slots[index].PawnId!=pawn.thingIDNumber)index++;
        if(index==slots.Count){
            for(index=0;index<count;index++)if(!EmoteBudget.Owns(slots[index].PawnId))break;
            if(index==count)return;
        }
        if(index==count)count++;
        var s=slots[index];
        {
            var anchor=carryAnchors.GetValue(pawn,static _=>new CarryNameplateAnchor());
            if(anchor.Start!=face.emote.start||anchor.Row!=face.emote.row||anchor.View!=generation){
                bool continuingApparel=IsApparelReaction(anchor.Row)&&IsApparelReaction(face.emote.row)&&anchor.View==generation;
                anchor.ReactionDistance=0f;
                anchor.OverlapDistance=0f;
                anchor.LocalOverlapShift=0f;
                if(!continuingApparel)anchor.LabelShift=0f;
                anchor.Start=face.emote.start;
                anchor.Row=face.emote.row;
                anchor.View=generation;
                anchor.Offset=null;
                anchor.IndependentJoy=null;
                anchor.Resolved=false;
                anchor.LabelFrame=-100;
                var job=pawn.CurJob;
                anchor.HasDestination=job?.def==JobDefOf.HaulToCell&&job.targetB.Cell.InBounds(map);
                if(anchor.HasDestination)anchor.Destination=job.targetB.Cell.ToVector3Shifted();
            }
            if(anchor.Row==LoadClip||IsApparelReaction(anchor.Row))anchor.LastPresented=f;

            s.CarryAnchor=anchor;
        }
        var scale=props.GetVector("_ScreenScale");
        var tile=props.GetVector("_Tile");
        float opacity=props.GetFloat("_Opacity");
        // A later request can replace a slot between two repaints of the same game frame.
        if(s.PawnId!=pawn.thingIDNumber || s.Face!=face || s.Start!=face.emote.start ||
            s.Row!=face.emote.row || s.Phase!=phase || s.Fallback!=fallback || !s.LegacyTile.Equals(tile) ||
            !s.Model.Equals(model) || !s.Scale.Equals(scale) || s.Art.GetFloat("_Opacity")!=opacity)
            s.RenderedFrame=-1;
        s.Face=face;s.Start=face.emote.start;s.PawnId=pawn.thingIDNumber;s.Model=model;s.Scale=scale;
        s.WorldChatFrame=-1;s.Row=face.emote.row;s.Phase=phase;s.Fallback=fallback;s.LegacyTile=tile;
        s.Art.SetFloat("_Opacity",opacity);quad=mesh;
    }
    static void ChangeMap(Map current)
    {
        NativeEmotePages.Clear();
        ViewGeneration++;
        map=current;
        RatkinEmotes.BeginHead(null); // Drop the previous head's borrowed projection camera and bounds.
        EmoteBudget.Reset();
        surfaces.Clear();
        quad=null;
        count=0;
        requestsFrame=surfaceFrame=geometryReady=guiFrame=-100;
        foreach(var slot in slots){slot.Face=null;slot.ScreenRect=default;slot.Fallback=null;slot.CarryAnchor=null;}
    }

    static void SyncLabelMap(Map current)
    {
        if(pawnLabelMap==current)return;
        pawnLabelMap=current;
        pawnLabels.Clear();lastPawnLabels.Clear();currentPawnLabels.Clear();shiftedLabels.Clear();
        externalBubbleRects.Clear();
        externalDrawFrame=-1;
        externalPlacements.Clear();
        crowdRows.Clear();
        pawnLabelFrame=labelSnapshotFrame=worldChatLabelFrame=-1;worldChatLabels.Clear();
    }
    static void ReleaseSlotsFrom(int first)
    {
        if(camera!=null)camera.targetTexture=null;
        for(int i=first;i<slots.Count;i++){
            // Waylith destroys these standalone textures through Dispose, which already calls Release.
            UnityEngine.Object.Destroy(slots[i].Target);
            UnityEngine.Object.Destroy(slots[i].Art);
        }
        slots.RemoveRange(first,slots.Count-first);
        NativeEmotePages.Trim(first);
    }
    internal static void Reset()
    {
        ReleaseSlotsFrom(0);
        SyncLabelMap(null);
        ChangeMap(null);
        if(camera!=null)UnityEngine.Object.Destroy(camera.gameObject);
        camera=null;
        UnityEngine.Object.Destroy(erase);
        erase=null;
    }
    static void Submit(Camera c)
    {
        if(camera==null || c!=camera || renderingView!=ViewGeneration || map!=Find.CurrentMap)return;
        foreach(var s in surfaces)if(s.Ink.SetPass(0))Graphics.DrawMeshNow(s.Mesh,s.Matrix);
        erase.SetPass(0);Graphics.DrawMeshNow(quad,Matrix4x4.identity);
        var slot=slots[rendering];slot.Art.SetPass(0);Graphics.DrawMeshNow(quad,slot.Model);
    }

    static void BeginPawnLabels(out Map __state)
    {
        __state=collectingPawnLabels;
        if(__state!=null||Event.current?.type!=EventType.Repaint)return;
        SyncLabelMap(Find.CurrentMap);
        int frame=Time.frameCount;
        pawnLabelFrame=-1;
        bool external=ExternalBubbleLayout&&Find.CurrentMap!=null;
        if(!external&&(!Enabled||map==null||map!=Find.CurrentMap))return;
        shiftedLabels.RemoveWhere(x=>frame-x.LabelFrame>1);
        bool needsLabels=Track&&count!=0;
        if(!needsLabels&&shiftedLabels.Count==0&&!external)return;
        if(labelSnapshotFrame!=frame){
            (lastPawnLabels,currentPawnLabels)=(currentPawnLabels,lastPawnLabels);
            if(frame-labelSnapshotFrame>1)lastPawnLabels.Clear();
            labelSnapshotFrame=frame;
        }
        labelPass++;
        currentPawnLabels.Clear();
        pawnLabels.Clear();
        externalBubbleRects.Clear();
        externalDrawFrame=-1;
        pawnLabelFrame=frame;
        if(PlaybackMod.Preferences.ReplaceNativeEmotes && Find.Camera is {} labelCamera){
            pawnLabelProjection=labelCamera.projectionMatrix*labelCamera.worldToCameraMatrix;
            pawnLabelScale=Prefs.UIScale;
        }
        collectingPawnLabels=pawnLabelMap;
    }

    static void EndPawnLabels(Map __state)=>collectingPawnLabels=__state;

    static void EnterIsoNameplate(out bool __state)
    {
        __state=isoNameplate;
        isoNameplate=true;
    }

    static void LeaveIsoNameplate(bool __state)=>isoNameplate=__state;

    static IEnumerable<CodeInstruction> AdjustIsoNameplateRect(IEnumerable<CodeInstruction> instructions,MethodBase __originalMethod)
    {
        var rectType=typeof(Rect);
        var constructor=AccessTools.Constructor(rectType,new[]{typeof(float),typeof(float),typeof(float),typeof(float)});
        var shift=AccessTools.Method(typeof(EmoteComposite),nameof(ShiftIsoNameplate));
        var local=UniqueRect(__originalMethod);
        var code=new List<CodeInstruction>(instructions);
        if(local==null)return code;
        for(int i=0;i<code.Count;i++){
            if(code[i].opcode!=OpCodes.Call||!Equals(code[i].operand,constructor))continue;
            code.InsertRange(i+1,new[]{
                new CodeInstruction(OpCodes.Ldarg_0),
                new CodeInstruction(OpCodes.Ldloca_S,(byte)local.LocalIndex),
                new CodeInstruction(OpCodes.Call,shift)
            });
            break;
        }
        return code;
    }

    static Rect IsoNameplateInk(Rect bounds)
    {
        // IsoRim's rounded caps protrude half a row beyond the shared rectangle.
        bounds.xMin-=bounds.height*.5f;
        bounds.xMax+=bounds.height*.5f;
        return bounds;
    }

    static bool CapturingLabel(Pawn pawn) => collectingPawnLabels!=null && collectingPawnLabels==pawnLabelMap &&
        pawnLabelMap==Find.CurrentMap && pawn?.MapHeld==pawnLabelMap;

    static void ShiftIsoNameplate(Pawn pawn,ref Rect rect)
    {
        if(!CapturingLabel(pawn))return;
        rect.y+=PawnLabelDisplacement(pawn,IsoNameplateInk(rect));
        if(ExternalBubbleLayout){
            var row=crowdRows.GetValue(pawn,static _=>new OverlayRow());
            rect.y+=PlaceOverlayRow(IsoNameplateInk(rect),row,currentPawnLabels,null);
        }
    }

    static void AdjustPawnLabel(Pawn __0,ref Rect __1)
    {
        if(!isoNameplate)__1.y+=PawnLabelDisplacement(__0,__1);
    }

    static float PawnLabelDisplacement(Pawn pawn,Rect bounds)
    {
        if(!CapturingLabel(pawn)||!carryAnchors.TryGetValue(pawn,out var anchor)||anchor.View!=ViewGeneration||
           Time.frameCount-anchor.LastPresented>1&&anchor.LabelShift==0f)return 0f;
        if(anchor.LabelFrame==Time.frameCount)return anchor.LabelShift;
        bool apparel=IsApparelReaction(anchor.Row);
        float previous=apparel&&Time.frameCount-anchor.LabelFrame>1?0f:anchor.LabelShift;
        var displacement=apparel
            ? SeparateReactionLabel(pawn.thingIDNumber,bounds,previous,lastPawnLabels,Time.frameCount-anchor.LastPresented>1)
            : SeparatePawnLabel(pawn.thingIDNumber,bounds,previous,lastPawnLabels);
        anchor.LabelFrame=Time.frameCount;
        anchor.LabelShift=displacement;
        if(displacement!=0f)shiftedLabels.Add(anchor);else shiftedLabels.Remove(anchor);
        return displacement;
    }

    static float SeparateReactionLabel(int pawn,Rect label,float previous,IReadOnlyList<(int Pawn,Rect Bounds)> nearby,bool settling)
    {
        const float horizontalGap=4f, verticalGap=2f, maxStep=1.5f;
        float low=float.NegativeInfinity,high=float.PositiveInfinity,reference=label.y+previous;
        bool nominalOccupied=false;
        for(int i=0;i<nearby.Count;i++){
            var other=nearby[i];
            if(other.Pawn==pawn||label.xMin>=other.Bounds.xMax+horizontalGap||
               label.xMax<=other.Bounds.xMin-horizontalGap)continue;
            float above=other.Bounds.yMin-verticalGap-label.height;
            float below=other.Bounds.yMax+verticalGap;
            nominalOccupied|=label.y>above&&label.y<below;
            // Keep the previous row while the labels share horizontal space.
            // A walking pawn can carry its name past the same neighbor for many frames.
            if(reference<(above+below)*.5f)high=Mathf.Min(high,above);
            else low=Mathf.Max(low,below);
        }
        if(settling&&!nominalOccupied)return 0f;
        if(low>high){
            // This row closed. Find the nearest clear edge of the overlapping stack.
            low=reference;
            high=reference;
            for(int i=0;i<nearby.Count;){
                var other=nearby[i];
                if(other.Pawn==pawn||label.xMin>=other.Bounds.xMax+horizontalGap||
                   label.xMax<=other.Bounds.xMin-horizontalGap){i++;continue;}
                float above=other.Bounds.yMin-verticalGap-label.height;
                float below=other.Bounds.yMax+verticalGap;
                if(low>above&&low<below){low=above;i=0;}
                else if(high>above&&high<below){high=below;i=0;}
                else i++;
            }
            return (reference-low<=high-reference?low:high)-label.y;
        }
        float target=Mathf.Clamp(label.y,low,high);
        return Mathf.Clamp(Mathf.MoveTowards(reference,target,maxStep),low,high)-label.y;
    }

    static float SeparatePawnLabel(int pawn,Rect label,float previous,IReadOnlyList<(int Pawn,Rect Bounds)> nearby)
    {
        const float sidePadding=4f, gap=2f, maxStep=1.5f;
        float down=0f,up=0f;
        for(int i=0;i<nearby.Count;i++){
            var other=nearby[i];
            var rect=other.Bounds;
            if(other.Pawn==pawn||label.xMin>=rect.xMax+sidePadding||label.xMax<=rect.xMin-sidePadding||
               label.yMin>=rect.yMax+gap||label.yMax<=rect.yMin-gap)continue;
            down=Mathf.Max(down,rect.yMax+gap-label.yMin);
            up=Mathf.Min(up,rect.yMin-gap-label.yMax);
        }
        float desired=down==0f?0f:previous>0f?down:previous<0f?up:down<=-up?down:up;
        return Mathf.MoveTowards(previous,Mathf.Clamp(desired,-label.height-6f,label.height+6f),maxStep);
    }

    static void RecordPawnLabel(Pawn __0,Rect __1,float __2,bool __runOriginal)
    {
        if(!CapturingLabel(__0)||!__runOriginal||__2<=0f||__1.width<=0f||__1.height<=0f)return;
        var plate=isoNameplate?IsoNameplateInk(__1):__1;
        pawnLabels.Add(GenUI.ExpandedBy(plate,2f));
        for(int i=0;i<currentPawnLabels.Count;i++)
            if(currentPawnLabels[i].Pawn==__0.thingIDNumber)return;
        currentPawnLabels.Add((__0.thingIDNumber,plate));
    }

    // Bounds of the stock signed-distance contour and face region, from top to bottom.
    static readonly Vector4[] stockContourBands={
        new(0f, 0.0625f, 0.369f, 0.809f),
        new(0.0625f, 0.125f, 0.369f, 0.809f),
        new(0.125f, 0.1875f, 0.369f, 0.809f),
        new(0.1875f, 0.25f, 0.3046875f, 0.875f),
        new(0.25f, 0.3125f, 0.25390625f, 0.92578125f),
        new(0.3125f, 0.375f, 0.2265625f, 0.94921875f),
        new(0.375f, 0.4375f, 0.22265625f, 0.953125f),
        new(0.4375f, 0.5f, 0.2265625f, 0.953125f),
        new(0.5f, 0.5625f, 0.2421875f, 0.93359375f),
        new(0.5625f, 0.625f, 0.19921875f, 0.88671875f),
        new(0.625f, 0.6875f, 0.1484375f, 0.80078125f),
        new(0.6875f, 0.75f, 0.09375f, 0.19921875f)
    };

    sealed class CarryNameplateAnchor {
        internal int Start=-1, Row=-1, View=-1, LastPresented=-100, LabelFrame=-100;
        internal float LabelShift, ReactionDistance, OverlapDistance, LocalOverlapShift;

        internal bool Resolved, HasDestination;
        internal bool? IndependentJoy;
        internal Vector3 Destination;
        internal Vector2? Offset;
    }
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Pawn,CarryNameplateAnchor> carryAnchors=new();
    static bool NameplateClear(Rect tile,bool mirrored,Rect crop,IReadOnlyList<Rect> labels)
    {
        foreach(var band in stockContourBands){
            float left=mirrored?1f-band.w:band.z, right=mirrored?1f-band.z:band.w;
            var ink=Rect.MinMaxRect(tile.x+left*tile.width,tile.y+band.x*tile.height,
                tile.x+right*tile.width,tile.y+band.y*tile.height);
            if(ink.xMin<crop.xMin||ink.xMax>crop.xMax||ink.yMin<crop.yMin||ink.yMax>crop.yMax)return false;
            for(int i=0;i<labels.Count;i++)if(ink.Overlaps(labels[i]))return false;
        }
        return true;
    }


    static Vector2 ReactionOffset(float sideDistance,float width,float height)
    {
        // The stock tail tip sits at x .097 / .903 and y .738 of the tile.
        // Move along its outward ray so the tip continues to aim at the head.
        float outward=Mathf.Abs(sideDistance)*width;
        return new Vector2(sideDistance*width,-(.238f*height+.825f*(outward-.403f*width)));
    }

    static bool ReactionFits(Rect centered,Rect clip,IReadOnlyList<Rect> labels,float distance)
    {
        centered.position+=ReactionOffset(distance,centered.width,centered.height);
        return NameplateClear(centered,distance<0f,clip,labels);
    }

    static readonly List<(float Enter,float Leave)> reactionBlocks=new();

    static float ClearReactionRay(Rect tile,IReadOnlyList<Rect> labels,float side)
    {
        const float slope=.825f;
        float minimum=.5f*tile.width;
        reactionBlocks.Clear();
        float top=tile.y-.238f*tile.height+slope*.403f*tile.width;
        foreach(var band in stockContourBands){
            float left=tile.x+(side<0f?1f-band.w:band.z)*tile.width;
            float right=tile.x+(side<0f?1f-band.z:band.w)*tile.width;
            float yMin=top+band.x*tile.height,yMax=top+band.y*tile.height;
            for(int i=0;i<labels.Count;i++){
                var label=labels[i];
                float enter=side>0f?label.xMin-right:left-label.xMax;
                float leave=side>0f?label.xMax-left:right-label.xMin;
                enter=Mathf.Max(enter,(yMin-label.yMax)/slope);
                leave=Mathf.Min(leave,(yMax-label.yMin)/slope);
                if(enter<leave&&leave>minimum)reactionBlocks.Add((enter,leave));
            }
        }
        // Follow the local row of obstructions. A distant label across an open
        // stretch of a full bubble width does not displace this bubble.
        reactionBlocks.Sort(static (a,b)=>a.Enter.CompareTo(b.Enter));
        float farthest=minimum;
        foreach(var block in reactionBlocks){
            if(block.Enter>farthest+tile.width)break;
            farthest=Mathf.Max(farthest,block.Leave);
        }
        return farthest+1f;
    }

    static float ReactionCrowdCost(Rect tile,IReadOnlyList<Rect> labels,float side,float required)
    {
        float cost=required;
        for(int i=0;i<labels.Count;i++){
            var name=labels[i];
            if(!GenUI.ExpandedBy(tile,tile.width).Overlaps(name))continue;
            var nearby=tile;
            nearby.center=new Vector2(name.center.x,name.yMin+tile.height*.27f);
            cost=Mathf.Max(cost,ClearReactionRay(nearby,labels,side));
        }
        return cost;
    }

    static float ChooseReactionDistance(Rect tile,Rect viewport,IReadOnlyList<Rect> labels,float preferredSide,float previous)
    {
        float side=previous==0f?preferredSide:Mathf.Sign(previous);
        float required=ClearReactionRay(tile,labels,side);
        if(previous==0f){
            float other=ClearReactionRay(tile,labels,-side);
            bool clear=ReactionFits(tile,viewport,labels,side*required/tile.width);
            bool otherClear=ReactionFits(tile,viewport,labels,-side*other/tile.width);
            if(otherClear&&(!clear||(labels.Count>=3&&
               ReactionCrowdCost(tile,labels,-side,other)<ReactionCrowdCost(tile,labels,side,required)))){
                side=-side;
                required=other;
                clear=true;
            }
            return clear?side*required/tile.width:0f;
        }
        float next=Mathf.Max(required,Mathf.MoveTowards(Mathf.Abs(previous)*tile.width,required,1.5f));
        return ReactionFits(tile,viewport,labels,side*next/tile.width)?side*next/tile.width:previous;
    }

    static float NearbyCarrySide(Slot s,Camera src,Vector3 point)
    {
        float limit=152f*Prefs.UIScale;
        float best=limit*limit, side=0f;
        for(int i=0;i<count;i++){
            var carry=slots[i];
            if(carry.Row!=LoadClip||carry.CarryAnchor==null||!EmoteBudget.Owns(carry.PawnId))continue;
            var other=src.WorldToScreenPoint(carry.Model.MultiplyPoint3x4(Vector3.zero));
            float dx=other.x-point.x,dy=other.y-point.y;
            float distance=dx*dx+dy*dy;
            if(other.z<=0f||distance>=best)continue;
            best=distance;
            side=carry.CarryAnchor.Offset is {} chosen?Mathf.Sign(chosen.x):Mathf.Sign(carry.Scale.z);
        }
        return side;
    }

    static Vector2? PickNameplateAnchor(Slot s,Camera src,Vector3 point,Rect nominal,Rect crop,float ui)
    {
        bool mirrored=s.Scale.z<0f;
        float projection=s.CarryAnchor.HasDestination?src.WorldToScreenPoint(s.CarryAnchor.Destination).x-point.x:0f;
        bool moving=Mathf.Abs(projection)>4f/ui;
        float preferred=moving?Mathf.Sign(projection):(mirrored?-1f:1f);
        var approach=nominal;
        if(moving)approach.x+=preferred*nominal.width*.16f;
        if(s.Row==JoyClip){
            float carriedSide=NearbyCarrySide(s,src,point);
            if(carriedSide==0f)return null;
            // Keep concurrent bubbles on different sides from the first faded-in frame.
            preferred=-carriedSide;
        }
        // Check the initial anchor and the loaded carrier's first step.
        if((s.Row!=JoyClip||preferred==(mirrored?-1f:1f))&&NameplateClear(nominal,mirrored,crop,pawnLabels)&&
           (!moving||NameplateClear(approach,mirrored,crop,pawnLabels)))return null;
        float normalX=s.Scale.z*Screen.width*.5f/ui,normalY=s.Scale.w*Screen.height*.5f/ui;
        for(int i=0;i<2;i++){
            float side=i==0?preferred:-preferred;
            // Keep the stock bubble to one side of the nameplate.
            float outward=s.Row==JoyClip?.75f:.88f;
            // Align the stock tail's slope from the tip to the pawn's anchor.
            float rise=s.Row==JoyClip?.825f*(.238f+outward-.403f):.3121f;
            var candidate=new Vector2(side*nominal.width*outward,-nominal.width*rise);
            var shifted=nominal;
            shifted.position+=candidate-new Vector2(normalX,normalY);
            if(NameplateClear(shifted,side<0f,crop,pawnLabels))return candidate;
        }
        return null;
    }

    static bool HitsNameplate(Rect tile,bool mirrored,IReadOnlyList<Rect> labels)
    {
        foreach(var band in stockContourBands){
            float left=mirrored?1f-band.w:band.z, right=mirrored?1f-band.z:band.w;
            var ink=Rect.MinMaxRect(tile.x+left*tile.width,tile.y+band.x*tile.height,
                tile.x+right*tile.width,tile.y+band.y*tile.height);
            for(int i=0;i<labels.Count;i++)if(ink.Overlaps(labels[i]))return true;
        }
        return false;
    }

    static Vector2 AvoidNameplate(Rect centered,Rect viewport,Vector2 nominal,IReadOnlyList<Rect> labels,
        ref float distance,ref float localShift)
    {
        var tile=centered;
        tile.position+=nominal;
        if(distance==0f && localShift==0f && !HitsNameplate(tile,nominal.x<0f,labels))return nominal;
        float side=nominal.x<0f?-1f:1f;
        if(distance==0f){
            // A small outward and downward move clears the tail before the wider upward placement.
            var ray=new Vector2(side,.64f);
            for(float step=Mathf.Max(1f,localShift);step<=centered.width*.35f;step+=1f){
                var candidate=nominal+ray*step;
                tile.position=centered.position+candidate;
                if(!NameplateClear(tile,side<0f,viewport,labels))continue;
                localShift=step;
                return candidate;
            }
        }
        float preferred=side*ClearReactionRay(centered,labels,side)/centered.width;
        // Preserve the direction of an already visible actor. Another side may cross a wall.
        float choice=distance==0f&&ReactionFits(centered,viewport,labels,preferred)
            ? preferred:ChooseReactionDistance(centered,viewport,labels,side,distance);
        if(choice==0f || !ReactionFits(centered,viewport,labels,choice))return nominal;
        distance=choice;
        return ReactionOffset(choice,centered.width,centered.height);
    }

    static void ResolvePlacement(Slot s, Camera src, Vector3 at, float w, float h, Rect visible,
        IReadOnlyList<Rect> labels, bool labelsReady,
        out float x, out float y, out float screenX, out float screenY, out Rect screenRect)
    {
        float ui=Prefs.UIScale;
        screenX=s.Scale.z;screenY=s.Scale.w;
        var anchor=s.CarryAnchor;
        var viewport=Rect.MinMaxRect(src.pixelRect.xMin/ui,(Screen.height-src.pixelRect.yMax)/ui,
            src.pixelRect.xMax/ui,(Screen.height-src.pixelRect.yMin)/ui);
        var uiBubble=new Rect(visible.x/ui,(Screen.height-visible.yMax)/ui,w/ui,h/ui);
        // A social bubble keeps the placement family selected at its first draw,
        // including when a neighboring carry bubble appears or retires mid-play.
        bool isolatedJoy=s.Row==JoyClip&&anchor!=null&&
            (anchor.IndependentJoy??=NearbyCarrySide(s,src,at)==0f);
        if(anchor!=null&&(IsApparelReaction(s.Row)||isolatedJoy)){
            var centered=new Rect((at.x-w*.5f)/ui,(Screen.height-at.y-h*.5f)/ui,w/ui,h/ui);
            if(labelsReady&&(anchor.ReactionDistance!=0f||IsApparelReaction(s.Row)||
               !NameplateClear(uiBubble,s.Scale.z<0f,viewport,labels))){
                float side=s.Scale.z<0f?-1f:1f;
                anchor.ReactionDistance=ChooseReactionDistance(centered,viewport,labels,side,anchor.ReactionDistance);
            }
            if(anchor.ReactionDistance!=0f){
                var placed=ReactionOffset(anchor.ReactionDistance,centered.width,centered.height);
                screenX=placed.x*2f*ui/Screen.width;
                screenY=placed.y*2f*ui/Screen.height;
            }
        }
        x=Mathf.Floor(at.x-Size*.5f);y=Mathf.Floor(at.y-Size*.5f);
        if(anchor!=null&&anchor.ReactionDistance!=0f&&(IsApparelReaction(s.Row)||isolatedJoy)){
            // Translate the existing depth crop just enough to contain the translated sprite.
            var center=new Vector2(at.x+screenX*Screen.width*.5f,at.y-screenY*Screen.height*.5f);
            x=Mathf.Floor(Mathf.Clamp(x,center.x+w*.5f-Size+1f,center.x-w*.5f-1f));
            y=Mathf.Floor(Mathf.Clamp(y,center.y+h*.5f-Size+1f,center.y-h*.5f-1f));
        }
        screenRect=new Rect(x/ui,(Screen.height-y-Size)/ui,Size/ui,Size/ui);
        if(anchor!=null&&(s.Row is LoadClip or JoyClip)&&!isolatedJoy&&labelsReady&&!anchor.Resolved){
            var limit=screenRect;
            limit.xMin=Mathf.Max(limit.xMin,viewport.xMin);
            limit.xMax=Mathf.Min(limit.xMax,viewport.xMax);
            limit.yMin=Mathf.Max(limit.yMin,viewport.yMin);
            limit.yMax=Mathf.Min(limit.yMax,viewport.yMax);
            anchor.Offset=PickNameplateAnchor(s,src,at,uiBubble,limit,ui);
            anchor.Resolved=true;
        }
        if(anchor?.Offset is {} position&&!isolatedJoy){
            screenX=position.x*2f*ui/Screen.width;
            screenY=position.y*2f*ui/Screen.height;
        }
        if(anchor!=null&&labelsReady&&labels.Count!=0){
            var centered=new Rect((at.x-w*.5f)/ui,(Screen.height-at.y-h*.5f)/ui,w/ui,h/ui);
            var nominal=new Vector2(screenX*Screen.width*.5f/ui,screenY*Screen.height*.5f/ui);
            var placed=AvoidNameplate(centered,viewport,nominal,labels,ref anchor.OverlapDistance,ref anchor.LocalOverlapShift);
            if(placed!=nominal){
                screenX=placed.x*2f*ui/Screen.width;
                screenY=placed.y*2f*ui/Screen.height;
                var center=new Vector2(at.x+placed.x*ui,at.y-placed.y*ui);
                x=Mathf.Floor(Mathf.Clamp(x,center.x+w*.5f-Size+1f,center.x-w*.5f-1f));
                y=Mathf.Floor(Mathf.Clamp(y,center.y+h*.5f-Size+1f,center.y-h*.5f-1f));
                screenRect=new Rect(x/ui,(Screen.height-y-Size)/ui,Size/ui,Size/ui);
            }
        }
    }

    internal static bool TryDrawNativeChat(NativeChatReplacement.Episode episode)
    {
        int frame=Time.frameCount;
        if(requestsFrame!=frame || pawnLabelFrame!=frame-1 || pawnLabelMap!=Find.CurrentMap || count==0 || quad==null ||
            !IsCurrentView(episode.View))return false;
        var src=Find.Camera;
        if(src==null || pawnLabelScale!=Prefs.UIScale ||
            !pawnLabelProjection.Equals(src.projectionMatrix*src.worldToCameraMatrix))return false;
        if(worldChatLabelFrame!=frame){
            worldChatLabelFrame=frame;
            worldChatLabels.Clear();
            foreach(var (_,bounds) in currentPawnLabels)worldChatLabels.Add(bounds);
            if(externalDrawFrame==frame-1)worldChatLabels.AddRange(externalBubbleRects);
        }
        EmoteBudget.Refresh();
        for(int i=0;i<count;i++){
            var s=slots[i];
            if(s.PawnId!=episode.Speaker.thingIDNumber || s.Row!=JoyClip ||
                s.Face.emote.playingNativeChat!=episode || s.Face.emote.start!=s.Start ||
                !EmoteBudget.Owns(s.PawnId))continue;
            if(s.WorldChatFrame==frame)return true;
            var at=src.WorldToScreenPoint(s.Model.MultiplyPoint3x4(Vector3.zero));
            float ui=Prefs.UIScale,w=s.Scale.x*Screen.width*.5f,h=s.Scale.y*Screen.height*.5f;
            var visible=new Rect(at.x+s.Scale.z*Screen.width*.5f-w*.5f,at.y-s.Scale.w*Screen.height*.5f-h*.5f,w,h);
            if(at.z<=0f || !src.pixelRect.Overlaps(visible) || s.Art.GetFloat("_Opacity")<=0f)return false;
            Texture2D texture;
            Vector4 tile;
            if(NativeEmotePages.Enabled){
                if(!NativeEmotePages.TryGet(s.Row,s.Phase,slots.Count,out texture,out tile,readyOnly:true))return false;
            }else{
                texture=s.Fallback;
                tile=s.LegacyTile;
            }
            if(texture==null || texture.CoreTexture?.GpuResource==null)return false;
            ResolvePlacement(s,src,at,w,h,visible,worldChatLabels,true,out _,out _,out float screenX,out float screenY,out _);
            var viewport=Rect.MinMaxRect(src.pixelRect.xMin/ui,(Screen.height-src.pixelRect.yMax)/ui,
                src.pixelRect.xMax/ui,(Screen.height-src.pixelRect.yMin)/ui);
            var placed=new Rect((at.x+screenX*Screen.width*.5f-w*.5f)/ui,
                (Screen.height-at.y+screenY*Screen.height*.5f-h*.5f)/ui,w/ui,h/ui);
            if(!NameplateClear(placed,screenX<0f,viewport,worldChatLabels))return false;
            worldChatProperties.SetVector("_ScreenScale",new Vector4(s.Scale.x,s.Scale.y,screenX,screenY));
            worldChatProperties.SetVector("_Tile",tile);
            worldChatProperties.SetFloat("_Opacity",s.Art.GetFloat("_Opacity"));
            worldChatProperties.SetTexture("_MainTex",texture);
            NativeEmotePages.Pin(texture);
            Graphics.DrawMesh(quad,s.Model,s.Art,0,null,0,worldChatProperties);
            s.WorldChatFrame=frame;
            return true;
        }
        return false;
    }

    static void Composite()
    {
        if(Event.current.type!=EventType.Repaint)return;
        if(!Enabled){if(map!=null)Reset();return;}
        SyncMap(Find.CurrentMap);
        int view=ViewGeneration;
        if(Time.frameCount-requestsFrame>1){count=0;return;}
        if(count==0 || overflow || Time.frameCount-geometryReady>1)return;
        if(camera==null)return;
        bool update=guiFrame!=Time.frameCount;guiFrame=Time.frameCount;
        EmoteBudget.Refresh();var src=Find.Camera;
        if(src==null)return;
        var inputs=new CompositeInputs(src,src.projectionMatrix,src.worldToCameraMatrix,src.pixelRect,
            Screen.width,Screen.height,Prefs.UIScale,surfaceFrame,surfaces.Count);
        if(!update && inputs!=lastComposite)
            for(int i=0;i<count;i++)slots[i].RenderedFrame=-1;
        lastComposite=inputs;
        for(int i=0;i<count;i++){
            var s=slots[i];
            if(!EmoteBudget.Owns(s.PawnId)||s.WorldChatFrame==Time.frameCount)continue;
            var at=src.WorldToScreenPoint(s.Model.MultiplyPoint3x4(Vector3.zero));
            float w=s.Scale.x*Screen.width*.5f,h=s.Scale.y*Screen.height*.5f;
            var visible=new Rect(at.x+s.Scale.z*Screen.width*.5f-w*.5f,at.y-s.Scale.w*Screen.height*.5f-h*.5f,w,h);
            if(at.z<=0f || !src.pixelRect.Overlaps(visible))continue;
            if(s.RenderedFrame!=Time.frameCount){
                ResolvePlacement(s,src,at,w,h,visible,pawnLabels,pawnLabelFrame==Time.frameCount,
                    out float x,out float y,out float screenX,out float screenY,out s.ScreenRect);
                float rx=(float)Screen.width/Size,ry=(float)Screen.height/Size;
                var crop=Matrix4x4.identity;crop.m00=rx;crop.m11=ry;
                crop.m03=(Screen.width-2*x-Size)/Size;crop.m13=(2*y+Size-Screen.height)/Size;
                camera.CopyFrom(src);camera.enabled=false;camera.cullingMask=0;
                camera.projectionMatrix=crop*src.projectionMatrix;camera.worldToCameraMatrix=src.worldToCameraMatrix;
                camera.clearFlags=CameraClearFlags.Color;camera.backgroundColor=Color.clear;camera.targetTexture=s.Target;
                s.Art.SetVector("_ScreenScale",new Vector4(s.Scale.x*rx,s.Scale.y*ry,screenX*rx,screenY*ry));
                if(NativeEmotePages.TryGet(s.Row,s.Phase,slots.Count,out var native,out var tile)){
                    s.Art.mainTexture=native;s.Art.SetVector("_Tile",tile);
                }else if(s.Fallback!=null){
                    s.Art.mainTexture=s.Fallback;s.Art.SetVector("_Tile",s.LegacyTile);
                }else { s.ScreenRect=default; continue; }
                rendering=i;
                renderingView=view;
                try { camera.Render(); }
                finally {
                    renderingView=-1;
                    s.Art.mainTexture=null; // Keep the rendered target without retaining the source page.
                }
                if(view!=ViewGeneration || map!=Find.CurrentMap)return;
                s.RenderedFrame=Time.frameCount;
            }
            if(s.ScreenRect.width<=0)continue;
            ref var tracker=ref s.Face.emote;
            // Keep preparing the slot's texture and layout while the native marker owns this frame.
            if(s.Row==JoyClip && tracker.start==s.Start &&
                tracker.playingNativeChat?.NativeDrawFrame==Time.frameCount)continue;
            GUI.DrawTexture(s.ScreenRect,s.Target);
            if(tracker.start==s.Start)tracker.variants.AfterDraw(tracker.reason,tracker.row,tracker.socialPlaying);
        }
    }
}
