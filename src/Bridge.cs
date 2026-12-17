using System;
using System.Drawing;

enum Side { Right, Left, Bottom, Top }

class Bridge {
    public readonly Rectangle Local;
    public readonly Side Edge;
    public readonly int Begin, Length;
    readonly int width, height;
    public int X, Y;
    public bool Away;
    public bool Vertical { get { return Edge==Side.Top || Edge==Side.Bottom; } }
    public bool Negative { get { return Edge==Side.Left || Edge==Side.Top; } }

    public Bridge(Rectangle local, bool left, int w, int h)
        : this(local,left ? Side.Left : Side.Right,w,h,0,100) {}
    public Bridge(Rectangle local,Side side,int w,int h,int start,int end) {
        if (w<64 || h<64 || w>65535 || h>65535 || start<0 || end>100 || start>=end ||
            local.Width<64 || local.Height<64 || (uint)side>3) throw new ArgumentException();
        Local=local; Edge=side; width=w; height=h;
        int span=Vertical ? local.Width : local.Height;
        Begin=span*start/100;
        Length=span*end/100-Begin;
        if (Length<2) throw new ArgumentException();
    }
    static int Scale(int value,int from,int to) {
        return (int)Math.Round(Math.Max(0,Math.Min(from-1,value))*(double)(to-1)/(from-1));
    }
    int Along(Point p) { return (Vertical ? p.X-Local.Left : p.Y-Local.Top)-Begin; }
    public bool AtEdge(Point p) {
        return Local.Contains(p) && Along(p)>=0 && Along(p)<Length &&
            (Vertical ? p.Y==(Negative ? Local.Top : Local.Bottom-1)
                      : p.X==(Negative ? Local.Left : Local.Right-1));
    }
    public void Enter(Point p) {
        Away=true;
        X=Vertical ? Scale(Along(p),Length,width) : Negative ? width-3 : 2;
        Y=Vertical ? (Negative ? height-3 : 2) : Scale(Along(p),Length,height);
    }
    public void Move(int dx,int dy,bool dragging) {
        X+=dx; Y+=dy;
        int axis=Vertical ? Y : X;
        if (!dragging && (Negative ? axis>=(Vertical ? height : width) : axis<0)) Away=false;
        X=Math.Max(0,Math.Min(width-1,X));
        Y=Math.Max(0,Math.Min(height-1,Y));
    }
    public Point ReturnPoint {
        get {
            if (Vertical) return new Point(Local.Left+Begin+Scale(X,width,Length),
                Negative ? Local.Top+15 : Local.Bottom-16);
            return new Point(Negative ? Local.Left+15 : Local.Right-16,
                Local.Top+Begin+Scale(Y,height,Length));
        }
    }
}
