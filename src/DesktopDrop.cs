using System;
using System.Drawing;
using System.Windows.Forms;

// Two non-activating windows. Only the narrow strip on the source is an OLE target.
class EdgeWindow : Form {
    public EdgeWindow() {
        FormBorderStyle=FormBorderStyle.None;
        StartPosition=FormStartPosition.Manual;
        ShowInTaskbar=false;
        TopMost=true;
        BackColor=Color.FromArgb(29,128,129);
        ForeColor=Color.White;
        DoubleBuffered=true;
    }
    protected override bool ShowWithoutActivation { get { return true; } }
    protected override CreateParams CreateParams {
        get {
            var p=base.CreateParams;
            p.ExStyle |= 0x08000000 | 0x80; // WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW
            return p;
        }
    }
}

sealed class DesktopDrop : EdgeWindow {
    readonly Rectangle screen;
    readonly bool left,vertical;
    readonly Func<bool> available;
    readonly Func<string[],bool> offer;
    readonly Action<int> preview;
    readonly EdgeWindow hint=new EdgeWindow();
    readonly Timer timer=new Timer {Interval=25};
    readonly string destination;
    readonly Func<int> peerPosition;
    bool hovering;

    public DesktopDrop(Rectangle bounds,Side side,bool host,Func<bool> ready,
                       Func<string[],bool> send,Action<int> notify,Func<int> readPeer) {
        screen=bounds;
        left=side==Side.Left || side==Side.Top;
        vertical=side==Side.Top || side==Side.Bottom;
        available=ready;
        offer=send;
        preview=notify;
        peerPosition=readPeer;
        destination=host ? "Laptop" : "PC";
        Bounds=vertical ? new Rectangle(screen.Left,left ? screen.Top : screen.Bottom-32,screen.Width,32)
            : new Rectangle(left ? screen.Left : screen.Right-32,screen.Top,32,screen.Height);
        AllowDrop=true;
        Opacity=0.92;
        hint.Size=new Size(246,65);
        hint.Controls.Add(new Label {
            Dock=DockStyle.Fill, TextAlign=ContentAlignment.MiddleCenter,
            Text="Suelta en la franja para copiar\nal escritorio de este equipo"
        });
        DragEnter+=Over;
        DragOver+=Over;
        DragLeave+=delegate { LeaveStrip(); };
        DragDrop+=DropFiles;
        timer.Tick+=Tick;
        timer.Start();
    }
    protected override void OnPaint(PaintEventArgs args) {
        base.OnPaint(args);
        var g=args.Graphics;
        g.TranslateTransform(Width/2,Height/2);
        if (!vertical) g.RotateTransform(left ? -90 : 90);
        using (var layout=new StringFormat { Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center })
            g.DrawString("Soltar para copiar al escritorio · "+destination,Font,Brushes.White,PointF.Empty,layout);
    }
    void Over(object sender,DragEventArgs e) {
        if (!available() || (e.AllowedEffect & DragDropEffects.Copy)==0 ||
            !e.Data.GetDataPresent(DataFormats.FileDrop,false)) {
            e.Effect=DragDropEffects.None;
            LeaveStrip();
            return;
        }
        e.Effect=DragDropEffects.Copy;
        hovering=true;
        BackColor=Color.Teal;
        int span=vertical ? screen.Width : screen.Height;
        int offset=Math.Max(0,Math.Min(span-1,vertical ? e.X-screen.Left : e.Y-screen.Top));
        preview(1+(int)(offset*65534L/(span-1)));
    }
    void LeaveStrip() {
        if (!hovering) return;
        hovering=false;
        preview(0);
        BackColor=Color.FromArgb(29,128,129);
    }
    void DropFiles(object sender,DragEventArgs e) {
        e.Effect=DragDropEffects.None;
        try {
            if (!hovering || !available() || (e.AllowedEffect & DragDropEffects.Copy)==0) return;
            var paths=e.Data.GetData(DataFormats.FileDrop,false) as string[];
            if (paths!=null && offer(paths)) e.Effect=DragDropEffects.Copy;
        } catch (System.Runtime.InteropServices.COMException) { e.Effect=DragDropEffects.None; }
        finally { LeaveStrip(); Hide(); }
    }

    void Tick(object sender,EventArgs e) {
        Point p=Cursor.Position;
        bool ready=available();
        bool near=screen.Contains(p) && (vertical ? (left ? p.Y-screen.Top : screen.Bottom-1-p.Y)
            : (left ? p.X-screen.Left : screen.Right-1-p.X))<88;
        bool held=(MouseButtons & MouseButtons.Left)!=0;
        if (ready && near && held) {
            if (!Visible) Show();
        } else if (Visible && (!hovering || !ready || !near)) {
            LeaveStrip();
            Hide();
        }
        int remote=peerPosition();
        if (!ready || remote==0) {
            if (hint.Visible) hint.Hide();
            return;
        }
        int y=(int)((remote-1)*(screen.Height-1L)/65534);
        int x=(int)((remote-1)*(screen.Width-1L)/65534);
        hint.Location=vertical ? new Point(screen.Left+Math.Max(0,Math.Min(screen.Width-hint.Width,x-hint.Width/2)),
            left ? screen.Top+40 : screen.Bottom-40-hint.Height) : new Point(left ? screen.Left+40 : screen.Right-40-hint.Width,
            screen.Top+Math.Min(screen.Height-hint.Height,Math.Max(0,y-hint.Height/2)));
        if (!hint.Visible) hint.Show();
    }
    protected override void Dispose(bool disposing) {
        if (disposing) {
            timer.Dispose();
            LeaveStrip();
            hint.Dispose();
        }
        base.Dispose(disposing);
    }
}

partial class App {
    DesktopDrop drop;
    volatile int localHover, peerHover;
    void SetupDrop(Rectangle screen,Side side,bool host) {
        if (!active || !shareFiles.Checked || !mouse.Checked) return;
        drop=new DesktopDrop(screen,side,host,
            ()=>active && sendCopy.Enabled && transfers!=null && !transfers.Busy,
            paths=>OfferFiles(paths,true), value=>localHover=value, ()=>peerHover);
    }
    void RemoveDrop() {
        if (drop!=null) { drop.Dispose(); drop=null; }
        localHover=peerHover=0;
    }
}


