using System;

namespace SettingsPresentation;
public readonly record struct PixelPoint(double X,double Y);
public readonly record struct PixelQuad(PixelPoint TopLeft,PixelPoint TopRight,PixelPoint BottomLeft,PixelPoint BottomRight);
public static class PixelMount {
    private const double Tolerance=0.001;
    private static bool Near(double a,double b)=>double.IsFinite(a)&&double.IsFinite(b)&&Math.Abs(a-b)<=Tolerance;
    public static bool IsExact(PixelQuad q,int width,int height) {
        if(width<1||height<1)return false;
        var anchor=q.TopLeft;
        double x=Math.Round(anchor.X),y=Math.Round(anchor.Y);
        return Near(anchor.X,x)&&Near(anchor.Y,y)
            &&Near(q.TopRight.X,x+width)&&Near(q.TopRight.Y,y)
            &&Near(q.BottomLeft.X,x)&&Near(q.BottomLeft.Y,y+height)
            &&Near(q.BottomRight.X,x+width)&&Near(q.BottomRight.Y,y+height);
    }
}
