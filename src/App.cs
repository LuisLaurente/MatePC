using System;
using System.Drawing;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Windows.Forms;

partial class App : Form {
    const int Port = 48531;
    readonly ComboBox role = new ComboBox(), address = new ComboBox();
    readonly TextBox secret = new TextBox();
    readonly Button start = new Button();
    readonly Label status = new Label();
    int position = 500 + (500 << 16);
    volatile bool active;
    TcpListener listener;
    volatile TcpClient client;

    [STAThread] static void Main(string[] args) {
        SetProcessDPIAware();
        Application.EnableVisualStyles();
        bool fromLogin=Array.IndexOf(args,"--tray")>=0;
        string user;
        using (var identity=System.Security.Principal.WindowsIdentity.GetCurrent()) user=identity.User.Value;
        bool first;
        using (var signal=new EventWaitHandle(false,EventResetMode.AutoReset,
            @"Local\MatePC.Show."+user,out first)) {
            if (!first) {
                if (!fromLogin) signal.Set();
                return;
            }
            using (var app=new App()) {
                app.SetupTray(fromLogin,signal);
                Application.Run(app);
            }
        }
    }
    App() {
        Text = "MatePC   /   "+Release.Label;
        Font = new Font("Segoe UI", 10);

        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        DoubleBuffered = true;


        start.Text="Iniciar";
        role.DropDownStyle = ComboBoxStyle.DropDownList;
        role.Items.AddRange(new object[] { "PC principal", "Laptop" });
        role.SelectedIndexChanged += delegate { Configure(); };
        SetupReconnect(); SetupPairing(); SetupDiscovery(); SetupFiles(); SetupText(); SetupAudio(); SetupMouse(); SetupDashboard();
        role.SelectedIndex = PairStore.Exists(false) && !PairStore.Exists(true) ? 1 : 0;
        start.Click += delegate {
            if (active || retryWaiting) { Stop(); return; }
            if (locked || sleeping) { status.Text="Desbloquea Windows antes de iniciar."; return; }
            paused=false;
            pauseNotice=null;
            Connect(false);
        };
        FormClosing += delegate { closing=true; Stop(); };
    }

    void Connect(bool automatic) {
            try {
                bool host = role.SelectedIndex == 0;
                IPAddress ip;
                if (!IPAddress.TryParse(address.Text.Trim(),out ip)) throw new FormatException("Elige una PC o escribe una IPv4 válida.");
                if (ip.AddressFamily != AddressFamily.InterNetwork) throw new FormatException("Usa IPv4.");
                if (host) RefreshScreens();
                if (host && mouse.Checked && layout.Blocked) {
                    Page(0);
                    throw new InvalidOperationException("Elige un tramo de cruce libre en el diagrama.");
                }
                int mode=PairMode();
                if (automatic && (mode!=2 || profile==null || profile.Pair!=pairedId))
                    throw new InvalidOperationException("Vuelve a verificar el vínculo.");
                if (reconnect.Checked && (mode==0 || !LanDiscovery.Private(ip)))
                    throw new InvalidOperationException("La reconexión requiere un vínculo y una IPv4 privada.");
                byte[] key=ConnectionKey(host,mode);
                if (key.Length != 16) throw new FormatException("Revisa la clave.");
                if (host) {
                    listener = new TcpListener(ip, Port);
                    listener.Start(1);
                }
                bool stream = audio.Checked, clipboard = shareText.Checked, files = shareFiles.Checked;
                if ((stream || clipboard || files) && (IPAddress.IsLoopback(ip) || (!host && Array.IndexOf(Dns.GetHostAddresses(Dns.GetHostName()),ip)>=0)))
                    throw new Exception("Usa dos equipos distintos para compartir audio, texto o archivos.");
                Arm(host, ip); bool real = mouse.Checked; active = true;
                reconnect.Enabled=remember.Enabled=forget.Enabled=false;
                shareFiles.Enabled = shareText.Enabled = false;
                if (clipboard) textStatus.Text = "Esperando el enlace de texto…";
                audio.Enabled = false;
                audioStatus.Text = stream ? "Esperando el enlace de audio…" : "Audio desactivado.";
                role.Enabled = address.Enabled = false;
                secret.ReadOnly = true;
                start.Text = "Detener";
                status.Text = host ? "Esperando a la laptop…" : "Conectando…";
                BeginConnectionDiscovery(host,ip);
                ThreadPool.QueueUserWorkItem(delegate { Run(host, ip, key, real, stream, clipboard, files,mode); });
            } catch (Exception ex) {
                if (listener!=null) listener.Stop();
                Disarm();
                active=false;
                if (automatic && CanRetry(ex)) { Backoff(); return; }
                if (automatic) { CancelResume(); RetryControls(false); }
                status.Text=ex.Message;
            }
    }
    void Configure() {
        reconnect.Checked=false;
        manual=false;
        automaticIp=null;
        AudioHint();
        bool host = role.SelectedIndex == 0;
        layout=Arrangement.Local(host); RenderLayout();
        secret.ReadOnly = host;
        LoadPairFields();
        address.Items.Clear();
        address.Text = "";
        if (host) {
            foreach (var ip in Dns.GetHostAddresses(Dns.GetHostName()))
                if (ip.AddressFamily == AddressFamily.InterNetwork) address.Items.Add(ip.ToString());
            address.Items.Add("127.0.0.1");
            address.SelectedIndex = 0;
        }
        ConfigureDiscovery();
        status.Text = pairedId!=null ? "Verifica el vínculo y las funciones en ambos equipos. Pulsa Iniciar para conectar."
            : host ? "Elige tu IP local e inicia. Introduce la IP y la clave en la laptop."
                           : "Comprueba la IPv4 de la PC y escribe la clave que muestra.";
    }

    void Stop() {
        retryTimer.Stop();
        if (!closing) CancelResume();
        if (retryWaiting && !active && !closing) {
            RetryControls(false);
            status.Text=pauseNotice ?? "Reconexión detenida.";
            return;
        }
        waitingForLaptop=false;
        EndDiscovery();
        online=false; rtt=-1;
        active = false; CloseFiles(); StopText("Texto desactivado."); CloseAudio(); Disarm();
        start.Enabled = false;
        if (listener != null) listener.Stop();
        var socket = client;
        if (socket != null) socket.Close();
    }

    void Run(bool host, IPAddress ip, byte[] key, bool real, bool stream, bool clipboard, bool files,int mode) {
        string result = "Sesión finalizada.";
        bool recover=false;
        try {
            using (var socket = host ? listener.AcceptTcpClient() : new TcpClient()) {
                waitingForLaptop=false;
                client = socket;
                if (!active) return;
                
                if (!host) socket.Connect(ip, Port);
                socket.NoDelay = true;
                socket.ReceiveTimeout = socket.SendTimeout = 15000;
                if (host) BeginInvoke(new Action(delegate { if (active && client==socket) EndDiscovery(); }));
                secure=new SecureSession();
                var link=secure.Open(socket,key,host,real,stream,clipboard,files);
                ConfirmPair(link,socket,host,mode);
                if (!active) return;
                ExchangeLayout(link,host);
                if (!active) return;
                if (stream) OpenAudio(host,ip,link.AudioKey);
                if (clipboard) OpenText(host,ip,link.ClipboardKey);
                if (files) OpenFiles(host,ip,link.FileKey);
                if (host) listener.Stop();
                if (!active) return;
                Invoke(new Action(delegate { RememberSession(host,ip,mode); }));
                if (!active) return;
                online=true;
                if (real) { ControlMouse(link, host, socket, files); return; }
                BeginInvoke(new Action(delegate {
                    if (stream || clipboard || files) { status.Text = "Sesión conectada. Mouse y teclado desactivados."; return; }
                    status.Text = host ? "Conectado. Mueve el mouse sobre el esquema y observa el punto en la laptop."
                                       : "Conectado. El punto reproduce el movimiento de la PC dentro del esquema.";
                }));
                while (active) {
                    if (host) {
                        int p = Volatile.Read(ref position);
                        long sent=System.Diagnostics.Stopwatch.GetTimestamp();
                        link.Send(p & 65535, p >> 16,0,Math.Max(0,rtt));
                        int x,y,b,d;
                        link.Receive(out x,out y,out b,out d);
                        Measure(sent);
                        Thread.Sleep(33);
                    } else {
                        int x, y, buttons, wheel;
                        link.Receive(out x, out y, out buttons, out wheel);
                        if (x < 0 || x > 1000 || y > 1000) throw new FormatException();
                        int p = x + (y << 16);
                        rtt=wheel;
                        Interlocked.Exchange(ref position,p);
                        link.Send(0,0);
                    }
                }
            }
        } catch (Exception ex) {
            if (active) {
                recover=CanRetry(ex);
                result=ex.GetBaseException().Message;
            }
        }
        finally {
            if (listener != null) listener.Stop();
            CloseFiles();
            if (IsHandleCreated && !IsDisposed) {
                try { BeginInvoke(new Action(delegate { if (active) Disarm(); })); }
                catch (InvalidOperationException) {}
            }
            var text = textSession;
            if (text != null) text.Close();
            CloseAudio();
            if (soundThread != null && soundThread.IsAlive) soundThread.Join(1000);
            soundThread = null;
            if (secure!=null) secure.Dispose();
            secure=null;
            Array.Clear(key,0,key.Length);
            client = null;
            if (IsHandleCreated && !IsDisposed) {
                try { BeginInvoke(new Action(delegate {
                    bool retry=active && !localPause && recover && profile!=null && reconnect.Checked && !paused && !closing;
                    online=false; rtt=-1;
                    localPause=peerPause=false;
                    active = false; CloseFiles(); StopText("Texto desactivado."); CloseAudio(); Disarm();
                    shareFiles.Enabled = shareText.Enabled = true; TextHint();
                    ResetFiles("Archivos desconectados. Inicia una sesión para compartir.");
                    audio.Enabled = true; muteStream.Enabled = false; AudioHint();
                    mouse.Enabled = true; start.Enabled = role.Enabled = address.Enabled = true;
                    start.Text = "Iniciar";
                    secret.ReadOnly = host;
                    LoadPairFields();
                    if (!host) { layout=Arrangement.Local(false); RenderLayout(); }
                    waitingForLaptop=false;
                    discoveryToggle.Enabled=true;
                    ConfigureDiscovery();
                    if (retry && profile.Pair==pairedId) {
                        manual=false;
                        automaticIp=null;
                        address.Text=host || !profile.Discovery ? profile.Address : "";
                        Backoff();
                    }
                    else {
                        if (profile!=null && !closing) CancelResume();
                        status.Text=pauseNotice ?? (paused ? "Sesión pausada por Windows. Pulsa Iniciar al regresar." : result);
                    }
                })); } catch (InvalidOperationException) {}
            }
        }
    }

}




