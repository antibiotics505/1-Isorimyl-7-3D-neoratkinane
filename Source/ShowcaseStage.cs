using System.Numerics;
using UnityStubs.Rendering;
using Waylith.Rendering;
using RT=UnityEngine.RenderTexture;
using WColor=UnityEngine.Color;
using Material=Waylith.Rendering.Material;
using Mesh=Waylith.Graphics.Meshes.Mesh;

namespace RatkinSettingsPreview;

internal sealed class ShowcaseCleanup {
    List<Exception> failures;
    internal AggregateException Error => failures==null ? null : new AggregateException(failures);
    internal void Run(string name,Action release){
        try{release();}
        catch(Exception error){
            (failures??=new List<Exception>()).Add(new InvalidOperationException(name,error));
        }
    }
    internal void ThrowIfFailed(){
        if(Error is AggregateException error)throw error;
    }
}

// Called only during a visible frame. The actor adapter owns the source meshes and source arena.
internal sealed class ShowcaseStage : IDisposable {
    const int MaxDraws=384, MaxProperties=32768;
    static readonly int Sun=Shader.PropertyToID("_IsoSun"), View=Shader.PropertyToID("_IsoView");
    static readonly int Studio=Shader.PropertyToID("_PortraitStudio");
    internal static readonly Vector4 Key=new(-.6099085f,.6898965f,.3899415f,0);
    readonly Vector4 keyDirection;
    readonly DrawPropertyArena properties=new(1024);
    readonly List<MeshDrawCommand> output=new(128);
    readonly Dictionary<Material,Material> variants=new();
    readonly Func<Material,Shader> studioShader;
    readonly Func<Mesh,Mesh> approvedMesh;
    delegate void BakeItems(RT target,List<FinalDrawItem> items,UnityEngine.Camera camera,
        UnityEngine.Rect viewport,WColor? clear,Vector3? light);
    internal delegate FinalDrawItem MakeItem(in MeshDrawCommand command,DrawPropertyArena arena,
        string keywords,int order,string diagnostic,ushort hostOrder);
    readonly List<FinalDrawItem> items=new(128);
    ICameraTextureRenderer boundRenderer;
    Waylith.Graphics.GraphicsDevice device;
    BakeItems bake;
    MakeItem make;
    UnityEngine.Camera bakeCamera;
    RT target;
    bool closed,activeContent;
    int lastFrame=-1;
    double lastResize;
    internal int Submitted {get;private set;}
    internal long EstimatedTargetBytes=>target==null?0:(long)target.width*target.height*8;
    internal RT Texture=>target;
    internal ShowcaseStage(Func<Material,Shader> shader,Func<Mesh,Mesh> approvedMesh=null,Vector3? directionToLight=null){
        studioShader=shader;this.approvedMesh=approvedMesh;
        if(directionToLight is {} v){
            float len=v.LengthSquared();
            if(!float.IsFinite(len)||len<.001f)throw new ArgumentException("Invalid studio illumination");
            keyDirection=new Vector4(Vector3.Normalize(v),0);
        }else keyDirection=Key;
    }
    Material Variant(Material source){
        if(variants.TryGetValue(source,out var cached))return cached;
        var shader=studioShader?.Invoke(source);
        if(shader==null)return source;
        if(variants.Count>=128)throw new InvalidOperationException("Portrait material cache limit");
        var local=new Material(source);
        try{local.Shader=shader;variants.Add(source,local);return local;}
        catch{local.Dispose();throw;}
    }
    void BindBaker(ICameraTextureRenderer renderer){
        if(ReferenceEquals(boundRenderer,renderer))return;
        var type=renderer.GetType();
        if(type.FullName!="RimWorldWaylith.Rendering.CameraTextureBaker")
            throw new NotSupportedException("Unsupported portrait camera backend: "+type.FullName);
        var renderItems=type.GetMethod("RenderItems",new[]{typeof(RT),typeof(List<FinalDrawItem>),
            typeof(UnityEngine.Camera),typeof(UnityEngine.Rect),typeof(WColor?),typeof(Vector3?)})
            ?? throw new MissingMethodException(type.FullName,"RenderItems");
        var graphics=type.GetField("_graphicsDevice",
            System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)?.GetValue(renderer)
            as Waylith.Graphics.GraphicsDevice ?? throw new MissingFieldException(type.FullName,"_graphicsDevice");
        var submit=renderItems.CreateDelegate<BakeItems>(renderer);
        var maker=MeshDrawSubmission.DrawItemMaker ?? throw new InvalidOperationException("Portrait draw factory unavailable");
        bakeCamera??=new UnityEngine.Camera();
        device=graphics;bake=submit;make=maker.TryMake;boundRenderer=renderer;
    }
    static UnityEngine.Matrix4x4 ToUnity(Matrix4x4 matrix){
        var result=default(UnityEngine.Matrix4x4);
        for(int r=0;r<4;r++)for(int c=0;c<4;c++)result[r,c]=matrix[r,c];
        return result;
    }
    internal static bool BuildItems(List<MeshDrawCommand> commands,DrawPropertyArena arena,
        string keywords,MakeItem make,List<FinalDrawItem> rented){
        for(int i=0;i<commands.Count;i++){
            var command=commands[i];
            var item=make(in command,arena,keywords,i,null,0);
            if(item==null)return false;
            rented.Add(item);
        }
        return rented.Count!=0;
    }
    bool BakePrivate(ICameraTextureRenderer renderer,CameraView view){
        BindBaker(renderer);
        // Stock Render prepares uploads before TryMake, but resolves command ranges in ActiveArena.
        // Resolve the same draw items in this stage's arena, then use the baker's owned render pass.
        GpuTextureService.FlushPendingTextureCommands();
        device.MeshUploads.DrainPendingUploads();
        try{
            if(!BuildItems(output,properties,UnityEngine.Shader.GlobalKeywordKey,make,items))return false;
            bakeCamera.worldToCameraMatrix=ToUnity(view.View);
            bakeCamera.projectionMatrix=ToUnity(view.Projection);
            bakeCamera.cullingMask=view.CullingMask;
            bake(target,items,bakeCamera,new UnityEngine.Rect(0,0,1,1),WColor.clear,null);
            return true;
        }finally{
            foreach(var item in items)FinalDrawItem.Return(item);
            items.Clear();
        }
    }
    internal bool Render(int frame,double now,PhotoPlane plane,ShowcaseShot shot,CameraView camera,Vector3 cameraDirection,
        IReadOnlyList<MeshDrawCommand> actor,DrawPropertyArena source,ICameraTextureRenderer renderer,bool rim=true,float? rasterScale=null){
        if(closed)throw new ObjectDisposedException(nameof(ShowcaseStage));
        if(frame==lastFrame)return target!=null;
        var size=plane.Raster(rasterScale ?? (shot==ShowcaseShot.Eyes?1.25f:1f));
        if(size.w==0||actor.Count==0||renderer==null){Hide();return false;}
        if(actor.Count>MaxDraws||cameraDirection.LengthSquared()<.01f)throw new ArgumentException("Invalid actor submission or view");
        activeContent=true;
        bool grow=target==null||size.w>target.width||size.h>target.height;
        bool shrink=target!=null&&(size.w<target.width*.78f||size.h<target.height*.78f)&&now-lastResize>.7;
        if(grow||shrink){
            var next=new RT(size.w,size.h,24,UnityEngine.RenderTextureFormat.ARGB32,UnityEngine.RenderTextureReadWrite.Linear){
                antiAliasing=1,filterMode=UnityEngine.FilterMode.Bilinear,wrapMode=UnityEngine.TextureWrapMode.Clamp,name="Settings portrait"};
            try{if(!next.Create())throw new InvalidOperationException("Portrait GPU allocation failed");}
            catch{UnityEngine.Object.Destroy(next);throw;}
            var previous=target;
            target=next;
            lastResize=now;
            if(previous!=null)UnityEngine.Object.Destroy(previous);
        }
        try{
            output.Clear();properties.Clear();
            // Studio space has no map-height squash; the shader divides its normal by View.w.
            var forward=new Vector4(Vector3.Normalize(cameraDirection),1);
            foreach(var draw in actor){
                var original=source.GetProperties(draw.PropertyRange);
                if(properties.Count+original.Length+3>MaxProperties)throw new InvalidOperationException("Portrait property limit");
                var span=properties.Allocate(original.Length+3,out var range);
                // Replace existing IDs before appending any missing values (never duplicate an override).
                int count=0;
                foreach(var property in original)if(property.PropertyId!=Sun&&property.PropertyId!=View&&property.PropertyId!=Studio)span[count++]=property;
                span[count++]=DrawProperty.Vector(Sun,keyDirection);
                span[count++]=DrawProperty.Vector(View,forward);
                span[count++]=DrawProperty.Vector(Studio,new Vector4(.23f,.075f,rim?.045f:0,1));
                var mesh=approvedMesh?.Invoke(draw.Mesh)??draw.Mesh;
                output.Add(new MeshDrawCommand(mesh,Variant(draw.Material),new DrawPropertyRange(range.Start,count),
                    draw.Matrix,draw.SubmeshIndex,draw.PassId,draw.Instancing,draw.RenderQueueOverride,draw.Layer,draw.Storage));
            }
            if(!BakePrivate(renderer,camera))return false;
            Submitted++;lastFrame=frame;return true;
        }finally{output.Clear();}
    }
    internal void Hide(){
        if(!activeContent)return;
        activeContent=false;
        var previous=target;
        target=null;
        lastFrame=-1;
        var retired=variants.Values.ToArray();
        variants.Clear();
        var cleanup=new ShowcaseCleanup();
        var camera=bakeCamera;
        bakeCamera=null;boundRenderer=null;device=null;bake=null;make=null;
        if(camera!=null)cleanup.Run("bake camera",()=>UnityEngine.Object.Destroy(camera));
        if(previous!=null)cleanup.Run("render target",()=>UnityEngine.Object.Destroy(previous));
        cleanup.Run("stage commands",output.Clear);
        cleanup.Run("stage properties",properties.Clear);
        for(int i=0;i<retired.Length;i++)cleanup.Run("material "+i,retired[i].Dispose);
        cleanup.ThrowIfFailed();
    }
    public void Dispose(){
        if(closed)return;
        closed=true;
        Hide();
    }
}