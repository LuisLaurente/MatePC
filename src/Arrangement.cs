using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

sealed class Arrangement {
    public Rectangle[] Pc;
    public Size Notebook;
    public Side Edge;
    public int Index, Start, End=100;
    public bool Vertical { get { return Edge==Side.Top || Edge==Side.Bottom; } }
    public Rectangle ScreenArea { get { return Pc[Index]; } }
    public Rectangle Strip {
        get {
            Rectangle a=ScreenArea;
            if (Vertical) return Rectangle.FromLTRB(a.X+a.Width*Start/100,a.Top,a.X+a.Width*End/100,a.Bottom);
            return Rectangle.FromLTRB(a.Left,a.Y+a.Height*Start/100,a.Right,a.Y+a.Height*End/100);
        }
    }
    public Rectangle Laptop {
        get {
            var a=Strip;
            int w=Notebook.Width,h=Notebook.Height;
            return new Rectangle(Vertical ? a.Left+(a.Width-w)/2 : Edge==Side.Left ? a.Left-w : a.Right,
                Vertical ? (Edge==Side.Top ? a.Top-h : a.Bottom) : a.Top+(a.Height-h)/2,w,h);
        }
    }
    public Rectangle Line {
        get {
            var a=Strip;
            return Vertical ? new Rectangle(a.Left,Edge==Side.Top ? a.Top : a.Bottom-1,a.Width,1)
                : new Rectangle(Edge==Side.Left ? a.Left : a.Right-1,a.Top,1,a.Height);
        }
    }
    public bool Blocked {
        get {
            var test=Line;
            test.Offset(Edge==Side.Left ? -1 : Edge==Side.Right ? 1 : 0,Edge==Side.Top ? -1 : Edge==Side.Bottom ? 1 : 0);
            return Pc.Any(r=>r.IntersectsWith(test));
        }
    }
    public int Outer(Side side) {
        return Enumerable.Range(0,Pc.Length).OrderByDescending(i=>side==Side.Left ? -Pc[i].Left :
            side==Side.Top ? -Pc[i].Top : side==Side.Right ? Pc[i].Right : Pc[i].Bottom).First();
    }
    public static Arrangement Local(bool host) {
        var screens=Screen.AllScreens.Take(16).Select(s=>s.Bounds).ToArray();
        var plan=new Arrangement {Pc=host ? screens : new[]{new Rectangle(0,0,1920,1080)},
            Notebook=host ? new Size(1600,900) : Screen.PrimaryScreen.Bounds.Size};
        plan.Index=plan.Outer(Side.Right);
        return plan;
    }
    public byte[] Encode() {
        var block=new byte[272];
        using (var w=new BinaryWriter(new MemoryStream(block))) {
            w.Write(Pc.Length); w.Write(Index); w.Write((int)Edge); w.Write(Start); w.Write(End);
            foreach (var r in Pc) { w.Write(r.X); w.Write(r.Y); w.Write((ushort)r.Width); w.Write((ushort)r.Height); }
        }
        return block;
    }
    public static Arrangement Decode(byte[] data,Size local) {
        using (var r=new BinaryReader(new MemoryStream(data))) {
            int n=r.ReadInt32();
            var plan=new Arrangement {Index=r.ReadInt32(),Edge=(Side)r.ReadInt32(),Start=r.ReadInt32(),End=r.ReadInt32(),Notebook=local};
            if (n<1 || n>16 || (uint)plan.Index>=n || (uint)plan.Edge>3 || plan.Start<0 ||
                plan.Start>90 || plan.End>100 || plan.End-plan.Start<10) throw new InvalidDataException();
            plan.Pc=new Rectangle[n];
            for (int i=0;i<n;i++) {
                var a=new Rectangle(r.ReadInt32(),r.ReadInt32(),r.ReadUInt16(),r.ReadUInt16());
                if (a.Width<64 || a.Height<64 || Math.Abs((long)a.X)>200000 || Math.Abs((long)a.Y)>200000)
                    throw new InvalidDataException();
                plan.Pc[i]=a;
            }
            return plan;
        }
    }
}

sealed class MonitorMap : Control {
    public Arrangement Plan;
    public bool Editable, Connected, Host, Preview;
    public int Position;
    public Action<int,Side> Choose;
    public Action<int> PointMoved;
    Rectangle laptop;
    Rectangle[] monitors,dragTargets;
    bool moving;
    public MonitorMap() {
        DoubleBuffered=true;
        BackColor=Color.FromArgb(20,34,53);
        ForeColor=Color.White;
        AccessibleName="Distribución de pantallas";
    }
    protected override void OnPaint(PaintEventArgs args) {
        if (Plan==null) return;
        var g=args.Graphics;
        using(var dots=new SolidBrush(Color.FromArgb(42,59,78)))
            for(int x=12;x<Width;x+=18) for(int y=12;y<Height;y+=18) g.FillRectangle(dots,x,y,2,2);
        Rectangle area=Plan.Laptop;
        foreach(var r in Plan.Pc) area=Rectangle.Union(area,r);
        double scale=Math.Min((Width-64)/(double)area.Width,(Height-42)/(double)area.Height);
        Func<Rectangle,Rectangle> fit=r=>new Rectangle(
            (int)((Width-area.Width*scale)/2+(r.X-area.X)*scale),
            (int)((Height-area.Height*scale)/2+(r.Y-area.Y)*scale),
            Math.Max(1,(int)(r.Width*scale)),Math.Max(1,(int)(r.Height*scale)));
        monitors=Plan.Pc.Select(fit).ToArray();
        laptop=fit(Plan.Laptop);
        for(int i=0;i<monitors.Length;i++) DrawScreen(g,monitors[i],Plan.Pc[i].Size,
            !Host && !Connected ? "PC" : "Monitor "+(i+1),false);
        DrawScreen(g,laptop,Plan.Notebook,"Laptop",true);
        var line=fit(Plan.Line);
        if (Plan.Vertical) { line.Y-=2; line.Height=5; } else { line.X-=2; line.Width=5; }
        g.FillRectangle(Plan.Blocked ? Brushes.OrangeRed : Brushes.Aquamarine,line);
        if (Preview) {
            int x=(Position&65535)*(Width-1)/1000,y=(Position>>16)*(Height-1)/1000;
            g.FillEllipse(Brushes.Gold,x-5,y-5,11,11);
        }
    }
    void DrawScreen(Graphics g,Rectangle bounds,Size size,string title,bool portable) {
        var box=bounds;
        if (box.Width<12 || box.Height<12) return;
        box.Inflate(-4,-4);
        using (var brush=new SolidBrush(portable ? Color.FromArgb(10,99,100) : Color.FromArgb(41,62,89)))
            g.FillRectangle(brush,box);
        using (var pen=new Pen(portable ? Color.Turquoise : Color.FromArgb(151,175,204),2)) {
            g.DrawRectangle(pen,box);
            if (portable) g.DrawLine(pen,box.Left-3,box.Bottom+3,box.Right+3,box.Bottom+3);
        }
        string label=title;
        if (box.Height>=48 && box.Width>104)
            label+="\n"+(!Connected && portable==Host ? "Por conectar" : size.Width+" × "+size.Height);
        TextRenderer.DrawText(g,label,Font,box,Color.White,TextFormatFlags.HorizontalCenter |
            TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
    }
    protected override void OnMouseDown(MouseEventArgs e) {
        if (!Editable || monitors==null || e.Button!=MouseButtons.Left) return;
        if (laptop.Contains(e.Location)) { dragTargets=monitors; moving=true; Capture=true; Cursor=Cursors.SizeAll; }
        else for(int i=0;i<monitors.Length;i++) if (monitors[i].Contains(e.Location)) Choose(i,Plan.Edge);
    }
    protected override void OnMouseMove(MouseEventArgs e) {
        if (Preview && Host && ClientRectangle.Contains(e.Location))
            PointMoved(e.X*1000/(Width-1) | ((e.Y*1000/(Height-1))<<16));
        if (!moving || !Editable || monitors==null) return;
        int index=0; double best=double.MaxValue;
        Side side=Plan.Edge;
        for(int i=0;i<dragTargets.Length;i++) {
            var r=dragTargets[i];
            double dx=e.X-r.Left-r.Width/2.0,dy=e.Y-r.Top-r.Height/2.0;
            double distance=dx*dx+dy*dy;
            if (distance>=best) continue;
            best=distance; index=i;
            side=Math.Abs(dx)*r.Height>Math.Abs(dy)*r.Width ? (dx<0 ? Side.Left : Side.Right)
                : (dy<0 ? Side.Top : Side.Bottom);
        }
        if (Plan.Edge!=side || Plan.Index!=index) Choose(index,side);
    }
    protected override void OnMouseUp(MouseEventArgs e) {
        moving=false; Capture=false; Cursor=Cursors.Default;
    }
    protected override void OnMouseCaptureChanged(EventArgs e) {
        if (!Capture) { moving=false; Cursor=Cursors.Default; }
    }
}

