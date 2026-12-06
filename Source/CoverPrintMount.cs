using UnityEngine;
using SettingsPresentation;
namespace RatkinFacePlaybackTest;

// These strips only contain the sleeve, matte and inset page shadow.
// Coordinates are the half-pixel boundaries from the same reference captures.
internal sealed class CoverPrintMount : IBookMount {
    sealed class Size {
        internal readonly float Width,Height;
        internal readonly Rect Page;
        readonly Texture2D top,bottom,left,right;
        internal Size(string name,float width,float height,Rect page,Func<string,Texture2D> read){
            Width=width;Height=height;Page=page;
            top=read("Print"+name+"Top");bottom=read("Print"+name+"Bottom");
            left=read("Print"+name+"Left");right=read("Print"+name+"Right");
        }
        internal void Draw(Rect area){
            float sx=area.width/Width,sy=area.height/Height;
            void Strip(Rect local,Texture2D tex){
                if(tex!=null)GUI.DrawTexture(new Rect(area.x+local.x*sx,area.y+local.y*sy,local.width*sx,local.height*sy),tex);
            }
            Strip(new Rect(0,0,Width,Page.y),top);
            Strip(new Rect(0,Page.yMax,Width,Height-Page.yMax),bottom);
            Strip(new Rect(0,Page.y,Page.x,Page.height),left);
            Strip(new Rect(Page.xMax,Page.y,Width-Page.xMax,Page.height),right);
        }
    }
    readonly Size wide,medium,narrow;
    Size selected;
    internal CoverPrintMount(Func<string,Texture2D> read){
        wide=new("Wide",1100,769,new Rect(42.5f,42.5f,1015,680),read);
        medium=new("Medium",650,552,new Rect(23.5f,23.5f,603,500),read);
        narrow=new("Narrow",430,804,new Rect(19.5f,19.5f,391,760),read);
    }
    public Rect Arrange(float width,out Vector2 canvas){
        selected=width<=560?narrow:width<=780?medium:wide;
        canvas=new Vector2(selected.Width,selected.Height);
        return selected.Page;
    }
    public void Draw(){selected.Draw(new Rect(0,0,selected.Width,selected.Height));}
    internal void Draw(Rect area)=>selected.Draw(area);
}
