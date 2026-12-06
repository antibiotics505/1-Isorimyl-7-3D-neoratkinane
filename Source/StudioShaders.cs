using Verse;
using UnityEngine;
using EMaterial=Waylith.Rendering.Material;
using EShader=Waylith.Rendering.Shader;

namespace RatkinSettingsPreview;

// Content adapter. Only variants generated from this same material family qualify.
internal sealed class StudioShaders : IDisposable {
    readonly record struct ProgramIdentity(string Key,string Name,string Vertex,string Fragment,string Keywords,bool Transparent);
    readonly Dictionary<EShader,EShader> variants=new();
    readonly Dictionary<ProgramIdentity,EShader> programs=new();
    readonly List<Material> handles=new();
    internal StudioShaders(IEnumerable<string> sourceDefs){
        try{
            foreach(string name in sourceDefs){
                var source=DefDatabase<ShaderDef>.GetNamedSilentFail(name)?.Shader;
                var local=DefDatabase<ShaderDef>.GetNamedSilentFail("SettingsStudio_"+name)?.Shader;
                if(source==null||local==null||!local.isSupported)continue;
                var a=new Material(source);handles.Add(a);
                var b=new Material(local);handles.Add(b);
                variants[a.engineMaterial.Shader]=b.engineMaterial.Shader;
            }
            foreach(var pair in variants){
                if(string.IsNullOrEmpty(pair.Key.Key))continue;
                var identity=Identity(pair.Key);
                if(!programs.TryAdd(identity,pair.Value))programs[identity]=null;
            }
        }catch{Dispose();throw;}
    }
    static ProgramIdentity Identity(EShader shader)=>new(shader.Key,shader.Name,
        shader.VertexShaderFileName,shader.FragmentShaderFileName,shader.KeywordKey,shader.Transparent);
    internal EShader Resolve(EMaterial input){
        var shader=input.Shader;
        if(shader==null)return null;
        if(variants.TryGetValue(shader,out var variant))return variant;
        // Language reload can recreate shader definitions while materials retain their shader handles.
        return string.IsNullOrEmpty(shader.Key)?null:programs.GetValueOrDefault(Identity(shader));
    }
    public void Dispose(){
        var retired=handles.ToArray();
        handles.Clear();
        variants.Clear();
        programs.Clear();
        var cleanup=new ShowcaseCleanup();
        for(int i=0;i<retired.Length;i++){
            var item=retired[i];
            cleanup.Run("studio material "+i,()=>UnityEngine.Object.Destroy(item));
        }
        cleanup.ThrowIfFailed();
    }
}