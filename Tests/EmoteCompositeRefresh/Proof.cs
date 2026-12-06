using RatkinFacePlaybackTest;
using UnityEngine;
using Verse;

class Proof {
    sealed class Actor(int id,int row) {
        readonly Pawn pawn=new(){thingIDNumber=id};
        public readonly FaceLive47.State Face=new(){emote={row=row,start=90}};
        EmoteBudget.Ticket ticket;
        static readonly Mesh quad=new();
        readonly Material material=new();
        readonly MaterialPropertyBlock properties=new();
        public void Queue(Texture2D art,float x,int phase=0,int generation=1){
            if(!EmoteBudget.Admit(ref ticket,pawn.thingIDNumber,Face.emote.start,Face.emote.row,false,new(x,300)))
                throw new InvalidOperationException("Actor was not admitted");
            properties.SetVector("_ScreenScale",new Vector4(.2f,.2f,0,0));
            properties.SetVector("_Tile",new Vector4(1,1,phase,0));
            properties.SetFloat("_Opacity",1);
            EmoteComposite.Queue(pawn,Face,quad,new Matrix4x4(new(x,300,1)),material,properties,phase,art,generation);
        }
        public void Leave()=>EmoteBudget.Leave(ticket);
    }

    static int failures;
    static void Check(string name,bool pass){
        Console.WriteLine($"{(pass?"PASS":"FAIL")} {name}");
        if(!pass)failures++;
    }

    static int Main(){
        var first=new Texture2D(17);var second=new Texture2D(42);
        var a=new Actor(1,1);var b=new Actor(2,5);
        EmoteComposite.Begin(1);a.Queue(first,100);EmoteComposite.Repaint();
        Check("first request draws its own crop and artwork",GUI.Draws.SequenceEqual(new[]{(17,100f)}));
        EmoteComposite.Repaint();
        Check("unchanged repaint reuses the rendered target",EmoteComposite.Renders==1&&GUI.Draws.Last()==(17,100f));
        a.Leave();b.Queue(second,400);EmoteComposite.Repaint();
        Check("same frame replacement paints the new owner at its own anchor",GUI.Draws.Last()==(42,400f));
        int calls=EmoteComposite.Renders;b.Queue(second,400);EmoteComposite.Repaint();
        Check("duplicate queue with unchanged inputs reuses the target",calls==EmoteComposite.Renders);
        b.Queue(first,410,1);EmoteComposite.Repaint();
        Check("same owner phase and pose change paints the new request",GUI.Draws.Last()==(17,410f));
        b.Leave();
        a=new Actor(3,1);b=new Actor(4,5);
        EmoteComposite.Begin(1);a.Queue(first,150);EmoteComposite.Repaint();a.Leave();b.Queue(null,400);
        int draws=GUI.Draws.Count;
        EmoteComposite.Repaint();
        Check("unavailable replacement artwork never presents or acknowledges predecessor",
            draws==GUI.Draws.Count&&b.Face.emote.variants.Draws==0);
        b.Queue(second,400);EmoteComposite.Repaint();
        Check("later available artwork can recover on the same frame",GUI.Draws.Last()==(42,400f));
        a=new Actor(5,1);b=new Actor(6,5);
        EmoteComposite.Begin(2);a.Queue(first,100);b.Queue(second,400);EmoteComposite.Repaint();
        int previous=EmoteComposite.Renders;
        b.Queue(first,450,1);EmoteComposite.Repaint();
        Check("one changed request rerenders only its own target",EmoteComposite.Renders==previous+1&&
            GUI.Draws.TakeLast(2).SequenceEqual(new[]{(17,100f),(17,450f)}));
        a=new Actor(7,1);
        EmoteComposite.Begin(1);a.Queue(first,100);EmoteComposite.Repaint();
        Find.Camera.worldToCameraMatrix=new Matrix4x4(new(45,0,0));EmoteComposite.Repaint();
        Check("camera movement between repaints moves the same accepted artwork",GUI.Draws.Last()==(17,145f));
        EmoteComposite.CaptureDepth();EmoteComposite.Repaint();
        Check("newly captured occluder is submitted before the same frame repeats",GUI.LastDepth==1);
        Find.CurrentMap=new Map();draws=GUI.Draws.Count;
        EmoteComposite.Repaint();
        Check("map change retires previous view targets before GUI draw",GUI.Draws.Count==draws&&EmoteComposite.Generation!=1);
        b=new Actor(8,5);
        b.Queue(second,400,generation:1);EmoteComposite.CaptureDepth();EmoteComposite.Repaint();
        Check("a late old generation cannot repopulate an empty map",GUI.Draws.Count==draws);
        b.Queue(second,400,generation:EmoteComposite.Generation);EmoteComposite.Repaint();
        Check("new generation recovers with only its current depth and actor",
            GUI.Draws.Last()==(42,445f)&&GUI.LastDepth==1&&GUI.Draws.Count==draws+1);
        return failures==0?0:1;
    }
}
