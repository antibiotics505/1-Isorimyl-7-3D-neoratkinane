using System.Buffers.Binary;
using System.IO.Compression;
using UnityEngine;

namespace RatkinFacePlaybackTest;

// Authored pixels remain fixed except where a recorded ink transition changes RGB.
internal sealed class CoverTitleInk : SettingsPresentation.IBookTitle {
    sealed record Ink(int Width,int Height,byte[] Surface,int[] Durations,byte[][] Changes);
    readonly CancellationTokenSource stop=new();
    Task<Ink> load;
    Ink ink;
    Texture2D texture;
    int frame;
    float next;
    internal CoverTitleInk(string path){var ct=stop.Token;load=Task.Run(()=>Read(path,ct),ct);}
    static Ink Read(string path,CancellationToken ct){
        try {
            using var file=File.OpenRead(path);
            using var decoder=new GZipStream(file,CompressionMode.Decompress);
            using var br=new BinaryReader(decoder);
            if(br.ReadUInt32()!=0x31494d57)return null;
            int w=br.ReadInt32(),h=br.ReadInt32(),n=br.ReadInt32();
            if(w<1 || w>2048 || h<1 || h>192 || n<1 || n>180)return null;
            byte[] surface=br.ReadBytes(checked(w*h*4));
            if(surface.Length!=w*h*4)return null;
            var durations=new int[n];var changes=new byte[n][];
            int total=0;
            for(int i=0;i<n;i++){
                ct.ThrowIfCancellationRequested();
                int ms=br.ReadInt32(),count=br.ReadInt32();
                if(ms<1 || ms>60000 || count<0 || count>w*h || count>400000-total)return null;
                total+=count;int bytes=count*8;var row=br.ReadBytes(bytes);
                if(row.Length!=bytes)return null;
                for(int j=0;j<bytes;j+=8)
                    if((uint)BinaryPrimitives.ReadInt32LittleEndian(row.AsSpan(j))>=(uint)(w*h))return null;
                durations[i]=ms;changes[i]=row;
            }
            return new Ink(w,h,surface,durations,changes);
        }catch(Exception e) when(e is IOException or InvalidDataException or UnauthorizedAccessException or OperationCanceledException){return null;}
    }
    static void Apply(Ink ink,byte[] row){
        for(int j=0;j<row.Length;j+=8){
            int dst=BinaryPrimitives.ReadInt32LittleEndian(row.AsSpan(j))*4;
            row.AsSpan(j+4,4).CopyTo(ink.Surface.AsSpan(dst,4));
        }
    }
    public Texture2D FrameAt(float now){
        if(load!=null && load.IsCompleted){
            ink=load.IsCompletedSuccessfully?load.Result:null;load=null;
            if(ink!=null)next=now+ink.Durations[0]/1000f;
        }
        if(ink==null || now<next)return texture;
        bool changed=false;
        if(now-next>.25f)next=now;
        for(int n=0;n<4 && now>=next;n++){
            frame=(frame+1)%ink.Changes.Length;
            var row=ink.Changes[frame];Apply(ink,row);changed|=row.Length>0;
            next+=ink.Durations[frame]/1000f;
        }
        if(changed){
            texture??=new Texture2D(ink.Width,ink.Height,TextureFormat.RGBA32,false){filterMode=FilterMode.Bilinear};
            texture.SetPixelData(ink.Surface,0,0);texture.Apply(false,false);
        }
        return texture;
    }
    public void Dispose(){
        stop.Cancel();stop.Dispose();load=null;ink=null;
        if(texture!=null){UnityEngine.Object.Destroy(texture);texture=null;}
    }
}
