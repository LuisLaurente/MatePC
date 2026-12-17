using System;
using System.Drawing;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Windows.Forms;

partial class App {
    [DllImport("wtsapi32.dll")]
    static extern bool WTSRegisterSessionNotification(IntPtr window,int scope);
    [DllImport("wtsapi32.dll")]
    static extern bool WTSUnRegisterSessionNotification(IntPtr window);
    readonly CheckBox reconnect=new CheckBox {
        Bounds=new Rectangle(373,414,328,31),Text="Reconectar al abrir y tras cortes"
    };
    readonly Timer retryTimer=new Timer { Interval=1000 };
    ResumeProfile profile;
    int countdown, delay=2;
    bool retryWaiting, paused, closing, watching, locked, sleeping;
    string pauseNotice;

    void SetupReconnect() {
        Controls.Add(reconnect);
        retryTimer.Tick+=delegate { RetryTick(); };
        remember.CheckedChanged+=delegate {
            if (!configuringPair && !active && !retryWaiting) {
                reconnect.Enabled=remember.Checked && watching;
                if (!remember.Checked) reconnect.Checked=false;
            }
        };
        Shown+=delegate {
            watching=WTSRegisterSessionNotification(Handle,0);
            reconnect.Enabled=watching && remember.Checked;
            if (!watching) {
                status.Text="No se pudo supervisar el bloqueo de Windows. Reconexión desactivada.";
                return;
            }
            try {
                var saved=ResumeProfile.Load();
                if (saved==null) return;
                role.SelectedIndex=saved.Host ? 0 : 1;
                if (saved.Pair!=pairedId || !remember.Checked || String.IsNullOrEmpty(pairedId)) {
                    ResumeProfile.Clear();
                    status.Text="El vínculo cambió. Revisa el equipo antes de iniciar.";
                    return;
                }
                profile=saved;
                mouse.Checked=saved.Mouse; audio.Checked=saved.Audio;
                shareText.Checked=saved.Text; shareFiles.Checked=saved.Files;
                if (saved.Host) {
                    layout.Edge=(Side)saved.Edge;
                    layout.Index=saved.Monitor<layout.Pc.Length ? saved.Monitor : layout.Outer(layout.Edge);
                    layout.Start=saved.From; layout.End=saved.To;
                    RenderLayout();
                }
                swapKey.SelectedIndex=saved.Swap;
                stopKey.SelectedIndex=saved.Stop;
                gain.Value=saved.Gain;
                discoveryToggle.Checked=saved.Discovery;
                reconnect.Checked=true;
                ScheduleRetry("Vínculo guardado.",3);
            } catch (Exception) {
                CancelResume();
                status.Text="No se pudo recuperar la configuración. Inicia manualmente.";
            }
        };
        FormClosed+=delegate {
            if (watching) WTSUnRegisterSessionNotification(Handle);
            retryTimer.Dispose();
        };
    }

    void SessionMessage(int message,int code) {
        if (closing || !IsHandleCreated) return;
        if (message==0x02B1) { // WM_WTSSESSION_CHANGE
            if (code==7 || code==2 || code==4 || code==6) locked=true;
            else if (code==8 || code==1 || code==3) locked=false;
            else return;
        } else if (message==0x218) { // WM_POWERBROADCAST
            if (code==4) sleeping=true;
            else if (code==7 || code==18) sleeping=false;
            else return;
        } else return;
        if ((locked || sleeping) && (active || retryWaiting || profile!=null)) {
            paused=true;
            Stop();
            status.Text="Sesión pausada por Windows. Pulsa Iniciar al regresar.";
        }
    }

    void CancelResume() {
        retryTimer.Stop();
        profile=null;
        delay=2;
        reconnect.Checked=false;
        try { ResumeProfile.Clear(); }
        catch (Exception) { pauseNotice="No se pudo borrar resume.bin. Revisa la configuración antes de abrir de nuevo."; }
    }
    void StopRetryOnly() {
        if (profile==null && !reconnect.Checked) return;
        CancelResume();
        trustNote.Text="Reconexión desactivada.";
    }
    void RememberSession(bool host,IPAddress ip,int mode) {
        if (!active || !reconnect.Checked || mode==0 || closing || paused) return;
        try {
            byte[] credential=PairStore.Load(host);
            if (credential==null) throw new InvalidDataException();
            string id;
            try { id=PairStore.Id(credential); }
            finally { Array.Clear(credential,0,credential.Length); }
            if (mode==2 && id!=pairedId) throw new InvalidDataException();
            var saved=new ResumeProfile {
                Host=host,Mouse=mouse.Checked,Audio=audio.Checked,Text=shareText.Checked,
                Files=shareFiles.Checked,Left=layout.Edge==Side.Left,Gain=gain.Value,Pair=id,
                Edge=(int)layout.Edge,Monitor=layout.Index,From=layout.Start,To=layout.End,
                Swap=swapKey.SelectedIndex,Stop=stopKey.SelectedIndex,
                Discovery=discoveryToggle.Checked,Address=ip.ToString(),
                Adapter=host ? ResumeProfile.AdapterFor(ip.ToString()) : ""
            };
            if (host && saved.Adapter.Length==0) throw new InvalidDataException();
            saved.Save();
            profile=saved;
            delay=2;
            trustNote.Text="Reconexión activada.";
        } catch (Exception) {
            CancelResume();
            trustNote.Text="Sin reconexión. No se guardó el perfil.";
        }
    }
    void RetryControls(bool waiting) {
        retryWaiting=waiting;
        if (!waiting && !active) Disarm();
        if (waiting && mouse.Checked && !registered)
            registered=RegisterHotKey(Handle,7,0x4003,StopCode);
        bool enabled=!waiting;
        role.Enabled=address.Enabled=mouse.Enabled=audio.Enabled=shareFiles.Enabled=shareText.Enabled=enabled;
        discoveryToggle.Enabled=enabled;
        EditLayout();
        remember.Enabled=enabled && pairedId!="";
        forget.Enabled=enabled && pairedId!=null;
        reconnect.Enabled=enabled && watching && remember.Checked;
        start.Enabled=true;
        start.Text=waiting ? "Detener" : "Iniciar";
    }
    void ScheduleRetry(string message,int seconds) {
        if (profile==null || closing || locked || sleeping || paused) return;
        RetryControls(true);
        countdown=seconds;
        status.Text=message+" Reintento en "+seconds+" s. Detener cancela la reconexión.";
        retryTimer.Start();
    }
    void Backoff() {
        ScheduleRetry("Esperando al equipo vinculado.",delay);
        delay=Math.Min(30,delay*2);
    }
    void RetryTick() {
        if (profile==null || closing || sleeping || locked || paused) return;
        try {
            if (active) {
                if (waitingForLaptop && profile.Host && profile.CurrentHostAddress()!=address.Text) {
                    waitingForLaptop=false;
                    listener.Stop();
                }
                return;
            }
            if (!retryWaiting) return;
            if (--countdown>0) {
                status.Text="Esperando al equipo vinculado. Reintento en "+countdown+" s. Detener cancela la reconexión.";
                return;
            }
            if (profile.Pair!=pairedId || PairMode()!=2) throw new InvalidDataException();
            string target=profile.Address;
            if (profile.Host) {
                target=profile.CurrentHostAddress();
                if (target==null) { Backoff(); return; }
            } else if (profile.Discovery) {
                if (discovery==null) {
                    ConfigureDiscovery();
                    if (discovery==null) {
                        CancelResume();
                        RetryControls(false);
                        status.Text="No se pudo detectar la PC. Introduce su IPv4 e inicia manualmente.";
                        return;
                    }
                }
                target=discovery.TrustedIp;
                if (target==null) {
                    // Refresh interface masks after an adapter or subnet change.
                    if (delay>=8) ConfigureDiscovery();
                    Backoff();
                    return;
                }
            }
            address.Text=target;
            retryWaiting=false;
            Connect(true);
        } catch (Exception) {
            if (active) { Stop(); return; }
            CancelResume();
            RetryControls(false);
            status.Text="No se pudo restaurar la conexión. Revisa el vínculo y la red.";
        }
    }
    static bool CanRetry(Exception ex) {
        return !(ex is InvalidDataException) && !(ex is System.Security.Authentication.AuthenticationException) &&
            (ex is IOException || ex is SocketException || ex is TimeoutException ||
             ex.GetBaseException() is SocketException);
    }
}


