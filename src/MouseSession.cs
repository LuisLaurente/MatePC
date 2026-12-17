using System;
using System.Collections.Concurrent;
using System.Drawing;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Windows.Forms;

partial class App {
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr hwnd, int id, uint mods, uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hwnd, int id);
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    readonly CheckBox mouse = new CheckBox { Text = "Permitir mouse y teclado", Bounds = new Rectangle(24, 381, 290, 30) };
    readonly Receiver receiver = new Receiver();
    Pad pad;
    bool registered;
    volatile bool localPause,peerPause;
    bool ControlPaused { get { return localPause || peerPause; } }

    void SetControlPause(bool local,bool peer) {
        if (!active || !online || !mouse.Checked) return;
        if (local!=localPause && profile!=null) {
            try {
                // A locally paused session may not restart with control enabled.
                if (local) ResumeProfile.Clear();
                else profile.Save();
            } catch (Exception) { StopRetryOnly(); }
        }
        localPause=local;
        peerPause=peer;
        if (pad!=null) pad.SuspendControl(ControlPaused);
        if (ControlPaused) {
            receiver.Release();
            int[] ignored;
            while (pending.TryTake(out ignored)) {}
            if (pad!=null) Publish(-1,0,0,0);
            status.Text=localPause ? "Control en pausa en este equipo. Reanuda desde el icono de la bandeja."
                : "El otro equipo pausó el mouse y el teclado.";
        } else {
            status.Text="Control reanudado. Detener con Ctrl + Alt + "+stopKey.Text+".";
        }
        UpdateTray();
    }

    void PeerControlState(bool value) {
        if (peerPause==value) return;
        Invoke(new Action(delegate { SetControlPause(localPause,value); }));
    }
    BlockingCollection<int[]> pending;
    Rectangle laptop;
    bool swapRegistered;
    uint StopCode { get { return (uint)Keys.F1+(uint)stopKey.SelectedIndex; } }
    void SetupMouse() { Controls.Add(mouse); }
    void Arm(bool host, IPAddress ip) {
        localPause=peerPause=false;
        laptop=Screen.PrimaryScreen.Bounds;
        if (mouse.Checked) {
            if (IPAddress.IsLoopback(ip) || (!host && Array.IndexOf(Dns.GetHostAddresses(Dns.GetHostName()), ip) >= 0))
                throw new Exception("Usa dos equipos distintos para controlar el mouse.");
            if (host && stopKey.SelectedIndex==swapKey.SelectedIndex)
                throw new Exception("Elige dos atajos diferentes en Preferencias.");
            if (!registered) registered=RegisterHotKey(Handle,7,0x4003,StopCode);
            if (!registered) throw new Exception("Atajo de parada ocupado. Cámbialo en Preferencias.");
            if (host) {
                swapRegistered=RegisterHotKey(Handle,8,0x4003,(uint)Keys.F1+(uint)swapKey.SelectedIndex);
                if (!swapRegistered) throw new Exception("Atajo de cambio ocupado. Cámbialo en Preferencias.");
            }
            pending=new BlockingCollection<int[]>(40);
        }
        mouse.Enabled=false;
    }
    void Disarm() {
        RemoveDrop();
        if (registered) UnregisterHotKey(Handle, 7);
        registered = false;
        if (swapRegistered) UnregisterHotKey(Handle,8);
        swapRegistered=false;
        if (pad != null) { pad.Dispose(); pad = null; }
        receiver.Release();
    }
    protected override void WndProc(ref Message m) {
        SessionMessage(m.Msg,unchecked((int)m.WParam.ToInt64()));
        if (m.Msg == 0x312 && m.WParam.ToInt32() == 7 && (active || retryWaiting)) Stop();
        if (m.Msg==0x312 && m.WParam.ToInt32()==8 && active && pad!=null && !ControlPaused) pad.SwitchScreen();
        base.WndProc(ref m);
    }
    void Publish(int x, int y, int mask, int delta) {
        if (!pending.TryAdd(new int[] { x, y, mask, delta })) Stop();
    }
    void ControlMouse(Link link, bool host, TcpClient socket, bool files) {
        int w, h, b, d;
        Invoke(new Action(delegate {
            if (!active) return;
            if (files) SetupDrop(host ? layout.Strip : laptop,host ? layout.Edge : (Side)((int)layout.Edge^1),host);
            if (host) {
                var bridge=new Bridge(layout.ScreenArea,layout.Edge,layout.Notebook.Width,layout.Notebook.Height,layout.Start,layout.End);
                pad=new Pad(bridge,Publish,Stop,stopKey.Text);
            }
            status.Text="Control activo. "+(host ? "Cambiar de equipo con Ctrl + Alt + "+swapKey.Text+". " : "")+
                "Detener con Ctrl + Alt + "+stopKey.Text+".";
        }));
        socket.ReceiveTimeout = socket.SendTimeout = 650;
        while (active) {
            if (host) {
                int[] item;
                bool hasItem=pending.TryTake(out item,100);
                long sent=System.Diagnostics.Stopwatch.GetTimestamp();
                if (hasItem && !ControlPaused) link.Send(item[0], item[1], item[2], item[3]);
                else link.Send(-1, localHover, localPause ? 1 : 0, 1+Math.Max(0,rtt));
                link.Receive(out w, out h, out b, out d);
                Measure(sent);
                PeerControlState(b==1);
                if (files) peerHover=h;
            } else {
                int x,y;
                link.Receive(out x, out y, out b, out d);
                if (x==-1 && d>0) { PeerControlState(b==1); rtt=d-1; if (files) peerHover=y; }
                if (x >= 0 || d == 0) Invoke(new Action(delegate {
                    if (active && !ControlPaused) receiver.Apply(laptop, x, y, b, d);
                }));
                link.Send(0, localHover,localPause ? 1 : 0);
            }
        }
    }
}







