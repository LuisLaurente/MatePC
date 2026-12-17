using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

partial class App {
    readonly CheckBox launchAtLogin=new CheckBox {Text="Iniciar en la bandeja al entrar en Windows"};
    readonly ToolStripMenuItem trayTitle=new ToolStripMenuItem {Enabled=false};
    readonly ToolStripMenuItem trayFeatures=new ToolStripMenuItem {Enabled=false};
    readonly ToolStripMenuItem trayPause=new ToolStripMenuItem();
    readonly ToolStripMenuItem trayStop=new ToolStripMenuItem("Desconectar");
    readonly ToolStripMenuItem trayAudio=new ToolStripMenuItem("Parar audio");
    readonly ToolStripMenuItem trayText=new ToolStripMenuItem("Parar texto");
    readonly ToolStripMenuItem trayFiles=new ToolStripMenuItem("Revisar archivos pendientes");
    NotifyIcon tray;
    ContextMenuStrip trayMenu;
    bool notified;
    System.Threading.EventWaitHandle showRequest;

    void SetupTray(bool fromLogin,System.Threading.EventWaitHandle signal) {
        showRequest=signal;
        var prefs=pages[3];
        Put(prefs,launchAtLogin,22,131,370,31);
        Caption(prefs,"Solo para este usuario y esta ruta del programa.",398,128,368,36,Slate);
        try { launchAtLogin.Checked=LoginShortcut.Configure(null); }
        catch (Exception ex) { launchAtLogin.Enabled=false; status.Text=ex.GetBaseException().Message; }
        launchAtLogin.Click+=delegate {
            bool enable=launchAtLogin.Checked;
            try {
                launchAtLogin.Checked=LoginShortcut.Configure(enable);
                if (enable && !launchAtLogin.Checked) { status.Text="Se mantuvo el inicio anterior."; return; }
                status.Text=enable ? "MatePC se abrirá en la bandeja cuando inicies sesión en Windows."
                    : "Inicio con Windows desactivado para este usuario.";
            } catch (Exception ex) {
                launchAtLogin.Checked=!enable;
                status.Text="No se pudo cambiar el inicio. "+ex.GetBaseException().Message;
            }
        };
        Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath) ?? SystemIcons.Application;
        trayMenu=new ContextMenuStrip();
        trayMenu.Items.Add(trayTitle);
        trayMenu.Items.Add(trayFeatures);
        trayMenu.Items.Add(new ToolStripSeparator());
        trayMenu.Items.Add("Abrir MatePC",null,delegate { RestoreWindow(); });
        trayMenu.Items.Add(trayFiles);
        trayFiles.Click+=delegate { Page(2); RestoreWindow(); };
        trayMenu.Items.Add("Preferencias",null,delegate { Page(3); RestoreWindow(); });
        trayMenu.Items.Add(new ToolStripSeparator());
        trayMenu.Items.Add(trayPause);
        trayMenu.Items.Add(trayAudio);
        trayMenu.Items.Add(trayText);
        trayMenu.Items.Add(trayStop);
        trayPause.Click+=delegate { if (online && mouse.Checked) SetControlPause(!localPause,peerPause); };
        trayAudio.Click+=delegate { if (muteStream.Enabled) StopAudioSharing(); };
        trayText.Click+=delegate { if (stopText.Enabled) StopTextSharing(); };
        trayStop.Click+=delegate { if (active || retryWaiting) Stop(); };
        trayMenu.Items.Add(new ToolStripSeparator());
        trayMenu.Items.Add("Salir de MatePC",null,delegate { Close(); });
        trayMenu.Opening+=delegate { UpdateTray(); };
        tray=new NotifyIcon { Icon=Icon,Text="MatePC",ContextMenuStrip=trayMenu,Visible=true };
        tray.MouseDoubleClick+=delegate(object sender,MouseEventArgs e) {
            if (e.Button==MouseButtons.Left) RestoreWindow();
        };
        tray.BalloonTipClicked+=delegate { RestoreWindow(); };
        Resize+=delegate {
            if (!closing && WindowState==FormWindowState.Minimized && Visible) {
                Hide();
                if (!notified) Notify("La sesión sigue disponible. Haz doble clic en el icono para volver.");
            }
        };
        if (fromLogin) {
            WindowState=FormWindowState.Minimized;
            Shown+=delegate {
                Hide();
                Notify("MatePC se inició en la bandeja. Haz doble clic para abrirlo.");
            };
        }
        FormClosed+=delegate {
            tray.Visible=false;
            tray.Dispose();
            tray=null;
            trayMenu.Dispose();
        };
    }

    void RestoreWindow() {
        if (closing || IsDisposed || locked || sleeping) return;
        if (pad!=null) pad.ReturnForDrop();
        if (WindowState==FormWindowState.Minimized) WindowState=FormWindowState.Normal;
        Show();
        BringToFront();
        Activate();
    }
    void Notify(string text) {
        if (tray==null || closing) return;
        notified=true;
        tray.ShowBalloonTip(4000,"MatePC",text,ToolTipIcon.Info);
    }
    void UpdateTray() {
        if (tray==null || closing) return;
        if (showRequest!=null && showRequest.WaitOne(0)) RestoreWindow();
        string state=connection.Text.TrimStart('●',' ');
        var features=new List<string>();
        bool connected=active && online;
        if (connected) {
            if (mouse.Checked) features.Add(ControlPaused ? "Control en pausa" : "Mouse y teclado");
            if (muteStream.Enabled) features.Add("Audio");
            if (stopText.Enabled && textSession!=null) features.Add("Texto");
            if (transfers!=null && fileSocket!=null) features.Add("Archivos");
        }
        string detail=features.Count==0 ? "Sin funciones compartidas" : String.Join(" · ",features);
        trayTitle.Text=state+(connected && rtt>=0 ? "   "+rtt+" ms" : "");
        trayFeatures.Text=detail;
        string tip="MatePC · "+state+(connected ? "\n"+detail : "");
        if (tip.Length>63) tip=tip.Substring(0,62)+"…";
        if (tray.Text!=tip) tray.Text=tip;
        trayPause.Enabled=connected && mouse.Checked;
        trayPause.Text=localPause ? "Reanudar mouse y teclado" : "Pausar mouse y teclado";
        trayAudio.Enabled=connected && muteStream.Enabled;
        trayText.Enabled=connected && stopText.Enabled;
        trayFiles.Visible=connected && acceptFiles.Enabled;
        trayStop.Enabled=active || retryWaiting;
        trayStop.Text=retryWaiting ? "Cancelar reconexión" : "Desconectar";
    }
}

