using RimWorld;
using UnityEngine;
using Verse;
namespace RatkinFacePlaybackTest;
static partial class Clothing59 {
    // Actor-owned result and property blocks. Catalog meshes/materials are borrowed.
    internal sealed class BookGarment : IDisposable {
        readonly Pawn pawn;
        readonly Outfit outfit=new();
        readonly ApparelVisibility59.Selection selection;
        readonly MaterialPropertyBlock tint=new(),ink=new();
        Item item;
        bool disposed;
        internal Part WornBody {get;private set;}
        internal bool FoldedHands=>item.Asset.FoldedHands;
        internal Part Clothing=>item.Part;
        internal string Shape=>outfit.Shape;
        internal HandPlacement.Result SolvedHands=>outfit.Hands;

        internal BookGarment(Pawn pawn){
            if(pawn.Spawned||pawn.apparel?.WornApparel.Count!=1)
                throw new InvalidOperationException("Expected one private worn item");
            this.pawn=pawn;
            var worn=pawn.apparel.WornApparel;
            if(!ReferenceEquals(worn[0].Wearer,pawn))throw new InvalidOperationException("Preview garment owner");
            selection=ApparelVisibility59.Resolve(worn);
            // A late completion may invalidate only this private result, without retaining the actor.
            outfit.PrivateFitChanged=PrivateInvalidation(outfit);
        }
        static Action PrivateInvalidation(Outfit target){
            var weak=new System.WeakReference<Outfit>(target);
            return ()=>{if(weak.TryGetTarget(out var own)&&own.PrivateFitChanged!=null)own.Source=null;};
        }
        internal bool Prepare(){
            if(disposed||pawn.Spawned)return false;
            RefreshOutfit(pawn,outfit,selection);
            if(outfit.WaitingForFit||outfit.Box!=null||outfit.Native!=null||outfit.DrawItems.Length!=1)return false;
            item=outfit.DrawItems[0];
            if(item.Part?.mesh==null||item.Part.anchor!="body"||item.Asset.Mount!=null)return false;
            var original=outfit.BaseBody;
            if(original?.mesh==null)return false;
            WornBody=original.mesh.name.StartsWith("Body53_")?ResolvedBody(outfit,original,out _):original;
            return WornBody?.mesh!=null;
        }
        internal void Draw(float unitsPerPixel,Color? sample=null){
            var pose=DrawPosePart(item,false,false,false);
            var mesh=FinalGarmentMesh(item,pose,null,true,false,false,out var covered);
            var colour=sample??item.Apparel.DrawColor;
            tint.SetVector("_HairTone",new Vector4(colour.r,colour.g,colour.b,1));
            ink.SetColor("_Color",OutlineColour(colour));
            float width=Mathf.Clamp(unitsPerPixel*PlaybackMod.HairOutlinePixels,.0023f,PlaybackMod.HairOutlineMaxWidth)*PlaybackMod.OutlineScale;
            ink.SetFloat("_Width",width);
            ink.SetFloat("_DepthPush",Mathf.Clamp(width*12f,.03f,.18f));
            for(int sub=0;sub<(item.MaterialSlots?.Length??1);sub++){
                if(covered!=null&&mesh.GetIndexCount(sub)==0)continue;
                if(DrawOutlineSlot(item,sub))Graphics.DrawMesh(mesh,Matrix4x4.identity,item.Asset.Outline,0,null,sub,ink);
                var surface=SlotMaterial(item,sub,item.Surface);
                Graphics.DrawMesh(mesh,Matrix4x4.identity,GarmentSurface59.ContactBindingFor(pose,sub,surface),0,null,sub,tint);
            }
        }
        public void Dispose(){
            if(disposed)return;
            disposed=true;
            outfit.PrivateFitChanged=null;
            foreach(var owned in outfit.Items)owned.VeilMotion?.Release();
            item=null;
            WornBody=null;
        }
    }
}
internal enum BookFeature { None, Daily, Grip, Weapon, Effects, Palette, Missing }

internal readonly record struct BookTake(BookFeature Feature, bool Enabled) {
    internal bool UsesWeapon=>Feature is BookFeature.Grip or BookFeature.Weapon or BookFeature.Effects;
    internal bool UsesModel=>Feature!=BookFeature.Weapon||Enabled;
    internal bool UsesGrip=>Feature!=BookFeature.Grip||Enabled;
}

static partial class Clothing59 {
    internal static Part BookCartonBody(string shape,Part body)=>compressed.GetValueOrDefault(shape)??body;

    internal static bool DrawBookCarton(Apparel apparel,Pawn pawn,string shape) {
        if(!CartonReady(shape))return false;
        var matrix=Matrix4x4.Translate(Vector3.up*MountY(shape));
        Graphics.DrawMesh(carton.mesh,matrix,paper,0,null,0,paperBlock);
        var art=FrontArt(apparel,pawn);
        if(art.Tex is not {} tex||art.Area<=0)return false;
        var uv=art.UV;
        float aspect=tex.width*uv.z/(tex.height*uv.w);
        float width=Math.Min(cartonBounds.size.x*.80f,cartonBounds.size.y*.80f*aspect);
        var c=apparel.DrawColor;
        var block=new MaterialPropertyBlock();
        block.SetVector("_HairTone",new(c.r,c.g,c.b,1));
        block.SetVector("_UvST",uv);
        block.SetTexture("_MainTex",tex);
        var panel=Matrix4x4.TRS(new(0,cartonBounds.center.y,cartonBounds.max.z+.00055f),
            Quaternion.identity,new(width*.5f,width/aspect*.5f,1));
        Graphics.DrawMesh(print.mesh,matrix*panel,ink,0,null,0,block);
        return true;
    }
}

public static partial class WeaponEquipment59 {
    internal sealed class BookWeapon : IDisposable {
        const string Example="RK_Rifle";
        readonly Asset asset; readonly bool ownsAsset;
        readonly MaterialPropertyBlock tone=new(),contour=new(),flashBlock=new();
        readonly Material stroke,sprite;
        Material flash,flame;
        readonly float flashScale;
        readonly Mesh card;
        readonly Matrix4x4 held;
        readonly Vector3 muzzle,axis;
        internal BookWeapon() {
            asset=assets.GetValueOrDefault(Example);
            if(asset==null) {
                asset=LoadRegisteredAsset(Path.Combine(PlaybackMod.Pack.RootDir,"WeaponAssets59"),Example);
                ownsAsset=true;
            }
            var def=DefDatabase<ThingDef>.GetNamed(Example);
            var alpha=DefDatabase<ShaderDef>.GetNamed("RatkinPlaybackAlpha").Shader;
            card=new Mesh{name="Book equipment card"};
            card.vertices=new[]{new Vector3(-.5f,-.5f,0),new Vector3(.5f,-.5f,0),new Vector3(.5f,.5f,0),new Vector3(-.5f,.5f,0)};
            card.uv=new[]{Vector2.zero,Vector2.right,Vector2.one,Vector2.up};
            card.triangles=new[]{0,1,2,0,2,3,2,1,0,3,2,0};
            card.RecalculateNormals();
            sprite=new Material(alpha){name="Book native equipment sprite",mainTexture=def.graphic.MatSingle.mainTexture};
            sprite.SetFloat("_HasTexture",1);
            sprite.SetFloat("_Opacity",1);
            flashScale=Mathf.Clamp(def.Verbs.FirstOrDefault()?.muzzleFlashScale??1f,.2f,1.1f);
            if(asset==null)return;
            stroke=new Material(DefDatabase<ShaderDef>.GetNamed("RatkinCharacterSilhouette").Shader){
                name="Book native equipment ink"};
            var rotation=asset.HeldRotation;
            var scale=asset.Data.scale;
            held=Matrix4x4.TRS(asset.HeldContact-rotation*(asset.Grips["main"].Point*scale),rotation,Vector3.one*scale);
            var socket=asset.Sockets["muzzle"];
            var part=PartMatrix(socket.Part);
            MuzzleRay(part,socket,out muzzle,out axis);
            tone.SetVector("_HairTone",new(1,1,1,1));
            contour.SetColor("_Color",Clothing59.OutlineColour(Color.white));
        }
        Matrix4x4 PartMatrix(string id)=>id==asset.Data.mainPart?held:held*asset.Parts[id].Rest;

        Vector3 Palm(string id,float radius,Vector3 fallback) {
            if(id==null||!asset.Grips.TryGetValue(id,out var grip))return fallback;
            var matrix=PartMatrix(grip.Part);
            return matrix.MultiplyPoint3x4(grip.Point)-matrix.MultiplyVector(grip.Palm).normalized*(radius*grip.Radius);
        }
        internal void PlaceHands(float radius,ref Vector3 left,ref Vector3 right) {
            if(asset==null)return;
            left=Palm(asset.Data.heldLeftGrip,radius,left);
            right=Palm(asset.Data.heldRightGrip,radius,right);
        }
        internal void Draw(BookTake take,float phase,float pixel,Vector3 cameraForward){
            if(!take.UsesModel||asset==null) {
                var at=asset?.HeldContact??new Vector3(.15f,.53f,.36f);
                Graphics.DrawMesh(card,Matrix4x4.TRS(at,Quaternion.identity,new(.60f,.60f,1)),sprite,0);
                return;
            }
            float width=Mathf.Clamp(pixel*PlaybackMod.HairOutlinePixels,.0023f,PlaybackMod.HairOutlineMaxWidth)*PlaybackMod.OutlineScale;
            stroke.SetFloat("_Width",width);
            stroke.SetFloat("_DepthPush",Mathf.Clamp(width*12,.03f,.18f));
            foreach(var pair in asset.Parts) {
                var part=pair.Value;
                var mesh=FrameMesh(part,0);
                var matrix=PartMatrix(pair.Key);
                for(int i=0;i<part.Surfaces.Length;i++) {
                    if(part.HiddenAttachedSlots[i])continue;
                    if(PlaybackMod.ShowCharacterOutline&&part.Outline[i])
                        Graphics.DrawMesh(mesh,matrix,stroke,0,null,i,contour);
                    Graphics.DrawMesh(mesh,matrix,part.Surfaces[i],0,null,i,tone);
                }
            }
            if(take.Feature!=BookFeature.Effects||!take.Enabled)return;
            float age=Mathf.Repeat(phase,1.3f)-.25f;
            if(!MuzzleVisible(age))return;
            flash??=DefDatabase<FleckDef>.GetNamed("ShotFlash").graphicData.Graphic.MatSingle;
            flame??=CreateMuzzleFlame();
            DrawMuzzleFlash(age,flashScale,muzzle,axis,cameraForward,flash,flame,flashBlock,SubmitPortraitCard);
        }
        static void SubmitPortraitCard(Matrix4x4 matrix,Material material,MaterialPropertyBlock block)=>
            Graphics.DrawMesh(MeshPool.plane10,matrix,material,0,null,0,block);
        public void Dispose() {
            UnityEngine.Object.Destroy(card);
            UnityEngine.Object.Destroy(sprite);
            if(flame!=null)UnityEngine.Object.Destroy(flame);
            if(stroke!=null)UnityEngine.Object.Destroy(stroke);
            if(ownsAsset)foreach(var part in asset.Parts.Values) {
                UnityEngine.Object.Destroy(part.Mesh.mesh);
                if(part.Frames!=null)foreach(var frame in part.Frames)
                    if(frame!=null&&frame!=part.Mesh.mesh)UnityEngine.Object.Destroy(frame);
                foreach(var surface in part.Surfaces)UnityEngine.Object.Destroy(surface);
            }
        }
    }
}
