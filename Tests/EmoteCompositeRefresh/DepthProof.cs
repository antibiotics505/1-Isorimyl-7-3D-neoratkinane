using RatkinFacePlaybackTest;
using UnityEngine;
using Verse;

class DepthProof {
    static int failures;
    static void Check(string name,bool pass){
        Console.WriteLine($"{(pass?"PASS":"FAIL")} {name}");
        if(!pass)failures++;
    }
    static int Main(){
        foreach(string change in new[]{"mesh","transform","material"}){
            var mesh=new Mesh();
            var matrix=Matrix4x4.identity;
            var ink=new Material{shader=new("TerrainHard")};
            var pawn=new Pawn{thingIDNumber=17};
            var face=new FaceLive47.State{emote={row=1,start=90}};
            EmoteBudget.Ticket ticket=default;
            EmoteComposite.Begin(1);
            if(!EmoteBudget.Admit(ref ticket,17,90,1,false,new(100,300)))throw new InvalidOperationException();
            var props=new MaterialPropertyBlock();
            props.SetVector("_ScreenScale",new(.2f,.2f,0,0));
            EmoteComposite.Queue(pawn,face,new Mesh(),new(new(100,300,1)),new(),props,0,new(17),1);
            EmoteComposite.CaptureDepth(mesh,matrix,ink);
            EmoteComposite.Repaint();
            Check(change+" initial capture submits the original surface",GUI.LastDepth==1&&GUI.LastSurface==(mesh,matrix,ink));

            // GUI can run before this render frame's structural layer. The compositor accepts
            // the preceding frame's geometry for one frame while waiting for the new capture.
            Time.frameCount++;
            EmoteComposite.Repaint();
            int before=EmoteComposite.Renders;
            Check(change+" early repaint keeps the complete preceding depth",GUI.LastDepth==1&&GUI.LastSurface==(mesh,matrix,ink));
            if(change=="mesh")mesh=new Mesh();
            if(change=="transform")matrix=new(new(15,4,0));
            if(change=="material")ink=new Material{shader=new("TerrainHard")};
            EmoteComposite.CaptureDepth(mesh,matrix,ink);
            EmoteComposite.Repaint();
            Check(change+" equal-count replacement reaches the presented target",GUI.LastDepth==1&&GUI.LastSurface==(mesh,matrix,ink));
            Check(change+" replacement repaints exactly once",EmoteComposite.Renders==before+1);
            int after=EmoteComposite.Renders;
            EmoteComposite.Repaint();
            Check(change+" unchanged repeat keeps the completed render",EmoteComposite.Renders==after&&GUI.LastSurface==(mesh,matrix,ink));
        }
        return failures==0?0:1;
    }
}
