using System.Numerics;
using SettingsPresentation;
using UnityStubs.Rendering;
using Waylith.Rendering;
namespace RatkinSettingsPreview;
internal static class BookActorSubmission {
    internal static ActorPhotoFrame Submit(ShowcaseStage stage,int frame,double now,
        PhotoPlane plane,ShowcaseShot shot,CameraView view,Vector3 direction,
        IReadOnlyList<MeshDrawCommand> commands,DrawPropertyArena properties,ICameraTextureRenderer renderer,
        long ticket,Func<long,bool> current,Func<long,int,UnityEngine.RenderTexture,ActorPhotoFrame> takeOwnedFrame,
        RatkinFacePlaybackTest.PrivateActorOrder order=null) {
        if(!current(ticket))return null;
        var before=stage.Submitted;
        using(order?.Arm(renderer)){
            if(!stage.Render(frame,now,plane,shot,view,direction,commands,properties,renderer,rasterScale:2f) ||
               before==stage.Submitted || stage.Texture==null || !current(ticket) || order?.Sorted==false)return null;
        }
        var result=takeOwnedFrame(ticket,stage.Submitted,stage.Texture);
        if(result==null)return null;
        if(result.Selection==ticket && result.Sequence==stage.Submitted && current(ticket))return result;
        result.Dispose();return null;
    }
}