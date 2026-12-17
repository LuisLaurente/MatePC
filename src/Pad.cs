using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

sealed class Pad : Form {
    readonly Bridge bridge;
    readonly string shortcut;
    readonly Action<int,int,int,int> publish;
    readonly Action stop;
    readonly Timer timer = new Timer { Interval = 15 };
    int buttons, dwell;
    bool capturing;
    public Pad(Bridge b, Action<int,int,int,int> send, Action cancel, string stopKey) {
        bridge = b;
        shortcut = stopKey;
        publish = send;
        stop = cancel;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        TopMost = true;
        ShowInTaskbar = false;
        BackColor = Color.MidnightBlue;
        ForeColor = Color.White;
        Bounds = new Rectangle(b.Local.Left + b.Local.Width/2 - 210,
            b.Local.Top + b.Local.Height/2 - 120, 420, 240);
        timer.Tick += Tick;
        timer.Start();
    }
    Point Center { get { return new Point(Left + Width/2, Top + Height/2); } }
    protected override void OnPaint(PaintEventArgs e) {
        e.Graphics.DrawString("MatePC  •  Mouse y teclado en la laptop\nCtrl + Alt + "+shortcut+" para desconectar",
            SystemFonts.MessageBoxFont, Brushes.White, 25, 25);
    }
    bool ForwardKey(ref Message m) {
        int scan, flags;
        if (!capturing || !Focused || ActiveForm != this || !Capture ||
            !Keyboard.Decode(m.Msg, m.LParam.ToInt64(), out scan, out flags)) return false;
        publish(Keyboard.Packet, scan, flags, 0);
        return true;
    }
    public override bool PreProcessMessage(ref Message m) {
        return ForwardKey(ref m) || base.PreProcessMessage(ref m);
    }
    protected override void WndProc(ref Message m) {
        // WinForms may deliver key-up directly without preprocessing.
        if (!ForwardKey(ref m)) base.WndProc(ref m);
    }
    public void SuspendControl(bool suspend) {
        dwell=0;
        if (suspend) {
            timer.Stop();
            buttons=0;
            Release();
        } else timer.Start();
    }
    public void SwitchScreen() {
        if (buttons!=0 || MouseButtons!=MouseButtons.None) return;
        if (capturing) { ReturnForDrop(); return; }
        EnterRemote(bridge.Vertical ? new Point(bridge.Local.Left+bridge.Begin+bridge.Length/2,0) :
            new Point(0,bridge.Local.Top+bridge.Begin+bridge.Length/2));
    }
    void EnterRemote(Point p) {
        bridge.Enter(p);
        Show();
        Activate();
        if (Form.ActiveForm != this) { Hide(); Cursor.Position = bridge.ReturnPoint; return; }
        capturing = true;
        Cursor.Position = Center;
        Capture = true;
        Cursor.Hide();
        publish(bridge.X, bridge.Y, 0, 0);
    }
    void Tick(object sender, EventArgs args) {
        var p = Cursor.Position;
        if (!capturing) {
            if (bridge.AtEdge(p) && MouseButtons == MouseButtons.None) {
                if (++dwell >= 10) {
                    dwell = 0;
                    EnterRemote(p);
                }
            } else dwell = 0;
            return;
        }
        if (Form.ActiveForm != this || !Capture) { stop(); return; }
        if (p == Center) return;
        bridge.Move(p.X - Center.X, p.Y - Center.Y, buttons != 0);
        if (!bridge.Away) {
            Release();
            publish(-1, 0, 0, 0);
        } else {
            Cursor.Position = Center;
            publish(bridge.X, bridge.Y, buttons, 0);
        }
    }
    public void ReturnForDrop() {
        if (!capturing || buttons!=0) return;
        Release();
        publish(-1,0,0,0);
    }
    void Release() {
        if (!capturing) return;
        capturing = false;
        Capture = false;
        Cursor.Show();
        Cursor.Position = bridge.ReturnPoint;
        Hide();
    }
    static int Mask(MouseButtons b) {
        return b == MouseButtons.Left ? 1 : b == MouseButtons.Right ? 2 : b == MouseButtons.Middle ? 4 : 0;
    }
    protected override void OnMouseDown(MouseEventArgs e) {
        if (!capturing) return;
        buttons |= Mask(e.Button);
        publish(bridge.X, bridge.Y, buttons, 0);
    }
    protected override void OnMouseUp(MouseEventArgs e) {
        if (!capturing) return;
        buttons &= ~Mask(e.Button);
        publish(bridge.X, bridge.Y, buttons, 0);
        BeginInvoke(new Action(delegate { if (capturing) Capture = true; }));
    }
    protected override void OnMouseWheel(MouseEventArgs e) {
        if (capturing) publish(bridge.X, bridge.Y, buttons, e.Delta);
    }
    protected override void OnFormClosing(FormClosingEventArgs e) {
        stop();
        base.OnFormClosing(e);
    }
    protected override void Dispose(bool disposing) {
        if (disposing) { timer.Dispose(); Release(); }
        base.Dispose(disposing);
    }
}

class Receiver {
    [DllImport("user32.dll")] static extern void mouse_event(uint flags, int dx, int dy, int data, UIntPtr extra);
    readonly Keyboard keyboard = new Keyboard(Keyboard.Send);
    bool remote;
    int held;
    public void Apply(Rectangle screen, int x, int y, int buttons, int wheel) {
        if (x == Keyboard.Packet) {
            if (remote) keyboard.Apply(y, buttons);
            return;
        }
        if (x < 0) { Release(); return; }
        remote = true;
        if (x >= screen.Width || y >= screen.Height) throw new ArgumentException();
        Cursor.Position = new Point(screen.Left + x, screen.Top + y);
        SetButtons(buttons);
        if (wheel != 0) mouse_event(0x800, 0, 0, wheel, UIntPtr.Zero);
    }
    void SetButtons(int next) {
        for (int i=0; i<3; i++) {
            int bit = 1 << i;
            if (((held ^ next) & bit) != 0)
                mouse_event(((next & bit) != 0 ? 2u : 4u) << (2*i), 0, 0, 0, UIntPtr.Zero);
        }
        held = next;
    }
    public void Release() { remote = false; SetButtons(0); keyboard.Release(); }
}




