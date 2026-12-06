using UnityEngine;

namespace SettingsPresentation;

// Draw the native paper in the same clipped, rotated group as the actor.
internal sealed class LivePhotoPaper : IDisposable {
    readonly Texture2D tile;

    internal LivePhotoPaper(string path) {
        var next=new Texture2D(2,2,TextureFormat.RGBA32,false);
        try {
            if(!ImageConversion.LoadImage(next,File.ReadAllBytes(path),true))
                throw new InvalidDataException("Invalid polaroid paper texture.");
            next.wrapMode=TextureWrapMode.Repeat;
            next.filterMode=FilterMode.Bilinear;
            tile=next;
        }catch {
            UnityEngine.Object.Destroy(next);
            throw;
        }
    }

    internal void Draw(Rect rect,bool reducedMotion) {
        const float pitch=7f;
        float phase=reducedMotion?0f:(float)((Time.realtimeSinceStartupAsDouble/.88)%1);
        GUI.DrawTextureWithTexCoords(rect,tile,new Rect(-phase,phase,rect.width/pitch,rect.height/pitch),true);
    }

    public void Dispose()=>UnityEngine.Object.Destroy(tile);
}
