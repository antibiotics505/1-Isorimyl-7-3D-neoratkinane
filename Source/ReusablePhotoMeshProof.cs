using System;
using System.IO;
using System.Text.Json;
using UnityEngine;
using Verse;

namespace RatkinSettingsEntryProof;
internal sealed class ReusablePhotoMeshProof : IDisposable {
    readonly Texture2D current,incoming,mask;
    readonly Material material; readonly RenderTexture scratch;
    readonly int[] clip;
    readonly float dpr;
    readonly int cols,atlasW,atlasH,frames;
    internal ReusablePhotoMeshProof(string specRoot,string maskRoot,int phase){
        using var json=JsonDocument.Parse(File.ReadAllText(Path.Combine(maskRoot,"sweep-atlas.json")));
        var m=json.RootElement;
        clip=JsonSerializer.Deserialize<int[]>(m.GetProperty("clip"));dpr=m.GetProperty("dpr").GetSingle();
        cols=m.GetProperty("columns").GetInt32();atlasW=m.GetProperty("width").GetInt32();atlasH=m.GetProperty("height").GetInt32();frames=m.GetProperty("count").GetInt32();
        var shader=DefDatabase<ShaderDef>.GetNamedSilentFail("RatkinProof_RetainedPreviewMix")?.Shader;
        if(shader==null||!shader.isSupported)throw new InvalidDataException("Waylith UI composite shader unsupported");
        try {
            current=Load(Path.Combine(specRoot,"preview-layer-0.png"));
            incoming=Load(Path.Combine(specRoot,"preview-layer-23.png"));
            mask=Load(Path.Combine(maskRoot,"sweep-atlas.png"));
            material=new Material(shader);material.mainTexture=current;
            material.SetTexture("_NextTex",incoming); material.SetTexture("_MaskTex",mask);
            material.SetColor("_Color",Color.white); UpdatePhase(phase);
            if(Environment.GetEnvironmentVariable("RATKIN_NATIVE_PHOTO_BLIT_QA")=="1"){
                scratch=new RenderTexture(clip[2]-clip[0],clip[3]-clip[1],0,RenderTextureFormat.ARGB32){filterMode=FilterMode.Point};
                scratch.Create();
                Graphics.Blit(current,scratch,material);
            }
        }catch{Dispose();throw;}
    }
    static Texture2D Load(string f){
        var t=new Texture2D(2,2,TextureFormat.RGBA32,false){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
        if(!ImageConversion.LoadImage(t,File.ReadAllBytes(f),true)){UnityEngine.Object.Destroy(t);throw new InvalidDataException("Unreadable QA asset "+Path.GetFileName(f));}
        t.filterMode=FilterMode.Point;t.wrapMode=TextureWrapMode.Clamp;return t;
    }
    internal void UpdatePhase(int phase){
        int n=Math.Clamp(phase,0,frames-1),w=clip[2]-clip[0],h=clip[3]-clip[1];
        material.SetVector("_Peek",new Vector4((n%cols)*w/(float)atlasW,1-((n/cols+1)*h/(float)atlasH),w/(float)atlasW,h/(float)atlasH));
    }
    internal void Draw(Rect viewport){
        var r=new Rect(viewport.x+clip[0]/dpr,viewport.y+clip[1]/dpr,(clip[2]-clip[0])/dpr,(clip[3]-clip[1])/dpr);
        if(scratch!=null)GUI.DrawTexture(r,scratch,ScaleMode.StretchToFill,true);
        else if(Environment.GetEnvironmentVariable("RATKIN_NATIVE_PHOTO_CONTROL_QA")=="1")
            Graphics.DrawTexture(r,current);
        else Graphics.DrawTexture(r,current,material);
    }
    public void Dispose(){
        if(scratch!=null){scratch.Release();UnityEngine.Object.Destroy(scratch);}
        foreach(var item in new UnityEngine.Object[]{material,current,incoming,mask})if(item!=null)UnityEngine.Object.Destroy(item);
    }
}
