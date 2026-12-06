using UnityEngine;
using Verse;
namespace RatkinFacePlaybackTest;

internal sealed class PortraitPass {
    Clothing59.BookGarment garment;
    WeaponEquipment59.BookWeapon weapon;
    internal void Dispose(){garment?.Dispose();weapon?.Dispose();garment=null;weapon=null;}
    readonly Part[] rig;
    // The three swatches are the palette comparison authored for this row in the Site.
    static readonly Color[] palette={new(128f/255,89f/255,105f/255),new(170f/255,116f/255,92f/255),new(114f/255,144f/255,124f/255)};
    static readonly Color neutral=new(189f/255,175f/255,180f/255);
    readonly MaterialPropertyBlock skin=new(),hair=new(),brow=new();
    readonly PlaybackMod.BookInk ink=new();
    HandPlacement.Result hands;
    HandPoses.BookHandBlend handBlend;
    internal Bounds Bounds {get;}
    internal Vector3 PopupOrigin=>new(Bounds.center.x,EyeCentre.Y,Bounds.center.z);
    internal float PopupExtent {get;private set;}
    System.Numerics.Vector3 popupAxis;
    bool measuringPopup;
    internal void StartPopup(System.Numerics.Vector3 axis){popupAxis=axis;PopupExtent=0;measuringPopup=true;}
    internal void EndPopup(){measuringPopup=false;}
    void IncludePopupEdge(Mesh mesh,Matrix4x4 transform){
        if(!measuringPopup)return;
        var bounds=mesh.bounds;
        var lo=bounds.min;var hi=bounds.max;
        for(int i=0;i<8;i++){
            var corner=new Vector3((i&1)==0?lo.x:hi.x,(i&2)==0?lo.y:hi.y,(i&4)==0?lo.z:hi.z);
            var p=transform.MultiplyPoint3x4(corner)-PopupOrigin;
            PopupExtent=Mathf.Max(PopupExtent,p.x*popupAxis.X+p.y*popupAxis.Y+p.z*popupAxis.Z);
        }
    }
    internal int Front {get;}
    internal System.Numerics.Vector3 EyeCentre {get;}
    internal PortraitPass(Part[] source){
        rig=source.Where(p=>p.module.Owner.defaultVisible).ToArray();
        var bounds=rig[0].mesh.bounds;
        foreach(var part in rig)bounds.Encapsulate(part.mesh.bounds);
        Bounds=bounds;
        float centreZ(string slot)=>rig.Where(p=>p.module.Owner.slot==slot).Average(p=>p.mesh.bounds.center.z);
        var eyes=rig.Where(p=>p.module.Owner.slot=="iris").Select(p=>p.mesh.bounds.center).ToArray();
        EyeCentre=new(eyes.Average(p=>p.x),eyes.Average(p=>p.y),eyes.Average(p=>p.z));
        Front=Math.Sign(centreZ("iris")-centreZ("head"));
    }
    // Geometry occludes a discrete closed eye even when its optional iris spring is off.
    internal static bool OccludesIris(string slot,string name,string shape,bool interpolating,bool closed){
        if(slot!="iris")return false;
        if(interpolating)return closed;
        return shape=="close" || shape=="wink" && name.EndsWith("_L",StringComparison.Ordinal);
    }
    static Vector4 Tone(Color c)=>new(c.linear.r,c.linear.g,c.linear.b,1);
    internal bool Draw(Pawn pawn,FaceLive47.State state,int tick,float seconds,int width,int height,float unitsPerPixel,float idleAmount,BookTake take=default,float phase=0,int actorIndex=0,Pawn cartonPrintSource=null,Vector3 cameraForward=default){
        if(pawn.story==null)return false;
        bool missing=take.Feature==BookFeature.Missing;
        if(!missing){
            garment??=new Clothing59.BookGarment(pawn);
            if(!garment.Prepare())return false;
        }
        using (new PreviewPawnOwner.RandBlock()) {
            if(FaceLive47.ReadBook(pawn,state,tick,seconds,width,height)?.valid!=true)return false;
        }
        var transform=Matrix4x4.identity;
        skin.SetVector("_SkinTone",Tone(SkinPalette.ForFigure(pawn)));
        skin.SetFloat("_UseSkinTone",1);skin.SetVector("_Expression",state.expression);
        skin.SetVector("_NeckX",new Vector4(1,0,0,0));skin.SetVector("_NeckY",new Vector4(0,1,0,0));
        skin.SetVector("_NeckZ",new Vector4(0,0,1,0));
        var neck=ChildBody57.AdultNeck;skin.SetVector("_NeckOrigin",new Vector4(neck.x,neck.y,neck.z,.46f));
        var hairColour=pawn.story.HairColor;
        hair.SetVector("_HairTone",new Vector4(hairColour.r,hairColour.g,hairColour.b,1));
        var browColour=state.browColor;
        brow.SetVector("_HairTone",new Vector4(browColour.r,browColour.g,browColour.b,1));
        ink.Prepare(pawn,unitsPerPixel);
        var shape=missing?BodyProfile53.Read(pawn).Shape:garment.Shape;
        var body=BodyVariants53.ReferenceBody(shape);
        var worn=missing?(take.Enabled?Clothing59.BookCartonBody(shape,body):body):garment.WornBody;
        if(take.UsesWeapon)weapon??=new WeaponEquipment59.BookWeapon();
        bool hairDrawn=false,earsDrawn=false;
        foreach(var raw in rig){
            var p=BodyVariants53.Resolve(FaceLive47.Resolve(raw,state),body);
            if(!FaceLive47.DrawVisible(p,state)||OccludesIris(p.module.Owner.slot,p.mesh.name,state.lidShape,
                NormalBlinkLadder47.Active(state),NormalBlinkLadder47.Closed(state)))continue;
            switch(p.module.Owner.slot){
                case "hands": case "effects": continue;
                case "sclera":
                    p=NormalBlinkLadder47.PortraitSclera(p,state);
                    break;
                case "hair":
                    if(hairDrawn || HairAssetCatalog.Empty(pawn))continue;
                    if(!HairAssetCatalog.BookHair(pawn,out var mesh,out var palette))return false;
                    if(!EarAssetCatalog.BookHairFit(pawn,out var fit))return false;
                    IncludePopupEdge(mesh,fit);
                    ink.Hair(mesh,fit,palette.Length);
                    for(int i=0;i<palette.Length;i++)
                        if(mesh.GetIndexCount(i)>0)Graphics.DrawMesh(mesh,fit,palette[i],0,null,i,i==0?hair:null);
                    hairDrawn=true;continue;
                case "ears":
                    if(earsDrawn)continue;
                    for(int side=0;side<2;side++){
                        if(!EarAssetCatalog.BookEar(pawn,side,out var ear,out var mat,out var pose))return false;
                        IncludePopupEdge(ear,pose);
                        ink.Ear(ear,pose);
                        Graphics.DrawMesh(ear,pose,mat,0,null,0,hair);
                    }
                    earsDrawn=true;continue;
            }
            var meshForBody=p.module.Owner.slot=="body"?worn.mesh:p.mesh;
            var lid=NormalBlinkLadder47.StaticHead(p,state);
            if(p.module.Owner.slot=="head")IncludePopupEdge(meshForBody,transform);
            ink.Part(p,meshForBody,lid,transform);
            PlaybackMod.SubmitFigureSurface(p,p,meshForBody,lid,state,transform,skin,brow,hair,false);
        }
        if(missing) {
            if(take.Enabled&&!Clothing59.DrawBookCarton(cartonPrintSource.apparel.WornApparel[0],cartonPrintSource,shape))
                return false;
        } else garment.Draw(unitsPerPixel,take.Feature==BookFeature.Palette
            ?(take.Enabled?palette[actorIndex%palette.Length]:neutral):null);
        if(take.UsesWeapon)weapon.Draw(take,phase,unitsPerPixel,cameraForward);
        HandPoses.BookHands(pawn,seconds,idleAmount,worn,missing?null:garment.Clothing,!missing&&garment.FoldedHands,
            ref hands,skin,ink.Hand,ref handBlend,take,phase,weapon,missing?null:garment.SolvedHands);
        return true;
    }
}

// Use the map's authored shell materials. Only property blocks belong to this portrait.
public partial class PlaybackMod {
    internal sealed class BookInk {
        readonly MaterialPropertyBlock body=new(),head=new(),fur=new(),hair=new(),trim=new(),ear=new();
        static void Set(MaterialPropertyBlock block,Color color,float width){
            block.SetColor("_Color",color);block.SetFloat("_Width",width);
            block.SetVector("_IsoEye",Vector4.zero);
        }
        internal void Prepare(Pawn pawn,float pixel){
            if(!ShowCharacterOutline)return;
            var skin=SkinOutlineColor(SkinPalette.ForFigure(pawn));
            var c=pawn.story.HairColor;
            var coat=new Color(.02f+.22f*c.r,.015f+.22f*c.g,.015f+.22f*c.b,1);
            float bodyWidth=Mathf.Clamp(pixel*BodyOutlinePixels,.0023f,.016f)*OutlineScale;
            float hairWidth=Mathf.Clamp(pixel*HairOutlinePixels,.0023f,HairOutlineMaxWidth)*OutlineScale;
            Set(body,skin,bodyWidth);Set(head,skin,bodyWidth);
            // The portrait presents an unscaled head and neck. Keep the head shell behind
            // their overlap by shifting it along the orthographic view, away from the camera.
            head.SetFloat("_DepthPush",HeadOutlineDepth*2f);
            Set(fur,coat,Mathf.Clamp(pixel*1.15f,.0023f,.008f)*OutlineScale);
            Set(hair,coat,hairWidth);Set(trim,new Color(.065f,.055f,.07f,1),hairWidth);
            Set(ear,coat,Mathf.Clamp(pixel*2.6f,.0035f,.012f));
        }
        internal MaterialPropertyBlock Hand=>body;
        internal void Ear(Mesh mesh,Matrix4x4 matrix){
            if(ShowCharacterOutline)Graphics.DrawMesh(mesh,matrix,silhouette,0,null,0,ear);
        }
        internal void Hair(Mesh mesh,Matrix4x4 matrix,int count){
            if(ShowCharacterOutline)for(int i=0;i<count;i++)
                if(mesh.GetIndexCount(i)>0)Graphics.DrawMesh(mesh,matrix,hairSilhouette,0,null,i,i==0?hair:trim);
        }
        internal void Part(Part p,Mesh mesh,Part lid,Matrix4x4 matrix){
            bool mouth=p.module.Owner.slot=="mouth";
            if(!ShowCharacterOutline||!(p.module.silhouette||OutlineMouthPatch&&mouth))return;
            bool useFur=p.module.hairOutline;
            var material=useFur?silhouette:mouth?mouthSilhouette:p.anchor=="head"?headSilhouette:bodySilhouette;
            var block=useFur?fur:mouth||p.anchor=="head"?head:body;
            for(int i=0;i<p.materialIds.Length;i++){
                if(mouth&&!IsSkin(p.materialIds[i]))continue;
                Graphics.DrawMesh(mesh,matrix,material,0,null,i,block);
                if(lid!=null)Graphics.DrawMesh(lid.mesh,matrix,material,0,null,i,block);
            }
        }
    }
}