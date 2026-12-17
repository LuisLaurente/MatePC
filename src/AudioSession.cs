using System;
using System.Diagnostics;
using System.Drawing;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Windows.Forms;

partial class App {
    readonly CheckBox audio = new CheckBox { Text = "Audio de laptop a PC", Bounds = new Rectangle(24,453,220,30) };
    readonly Label audioStatus = new Label { Bounds = new Rectangle(24,501,680,46) };
    readonly Label level = new Label { Text = "Laptop 70 %", Bounds = new Rectangle(252,458,120,26) };
    readonly TrackBar gain = new TrackBar { Minimum=0, Maximum=100, Value=70, TickFrequency=10,
        Bounds = new Rectangle(370,450,195,45) };
    readonly Button muteStream = new Button { Text = "Parar audio", Bounds = new Rectangle(576,452,120,32),
        Enabled = false, BackColor = Color.SlateGray };
    volatile int volume = 70;
    TcpClient audioSocket;
    TcpClient sound { get { return Volatile.Read(ref audioSocket); } set { Volatile.Write(ref audioSocket,value); } }
    Thread soundThread;

    void SetupAudio() {
        Controls.AddRange(new Control[] { audio, audioStatus, level, gain, muteStream });
        gain.ValueChanged += delegate {
            volume = gain.Value;
            level.Text = "Laptop " + volume + " %";
        };
        audio.CheckedChanged += delegate { AudioHint(); };
        muteStream.Click += delegate { StopAudioSharing(); };
    }
    void StopAudioSharing() {
        StopRetryOnly();
        CloseAudio();
        muteStream.Enabled=false;
        audioStatus.Text="Audio detenido. Para reanudar, inicia una nueva sesión.";
    }
    void AudioHint() {
        gain.Visible = level.Visible = role.SelectedIndex == 0;
        audioStatus.Text = audio.Checked ? "Activa audio en ambos equipos. Se comparte toda la salida de la laptop, sin micrófono."
            : "Audio desactivado. El volumen de la laptop se ajusta en la PC.";
    }
    void CloseAudio() {
        var socket = Interlocked.Exchange(ref audioSocket, null);
        if (socket != null) socket.Close();
    }
    void ReportSound(TcpClient socket, string message, bool running) {
        try {
            BeginInvoke(new Action(delegate {
                if (!active || socket != sound) return;
                audioStatus.Text = message;
                muteStream.Enabled = running;
            }));
        } catch (InvalidOperationException) {}
    }
    void OpenAudio(bool host, IPAddress ip, byte[] key) {
        if (host && !listener.Server.Poll(5000000,SelectMode.SelectRead))
            throw new TimeoutException("La laptop no abrió el canal de audio.");
        var socket = host ? listener.AcceptTcpClient() : new TcpClient();
        sound = socket;
        if (!active) { CloseAudio(); return; }
        if (!host) socket.Connect(ip,Port);
        socket.NoDelay = true;
        socket.SendBufferSize = 16384;
        socket.ReceiveBufferSize = 32768;
        socket.ReceiveTimeout = socket.SendTimeout = 4500;
        var channel = secure.Open(socket,key,host);
        soundThread = new Thread(delegate() {
            try {
                if (host) ListenAudio(socket,channel);
                else StreamAudio(socket,channel);
            } catch(Exception ex) {
                ReportSound(socket,"Audio detenido. " + ex.GetBaseException().Message,false);
            } finally { socket.Close(); }
        });
        soundThread.IsBackground = true;
        soundThread.SetApartmentState(ApartmentState.STA);
        soundThread.Start();
    }
    void StreamAudio(TcpClient socket, Link channel) {
        using (var device = new AudioDevice(0)) {
            channel.Send(device.Rate & 65535, device.Rate >> 16);
            int ready,y,b,d;
            channel.Receive(out ready,out y,out b,out d);
            if (ready != 1 || sound != socket || !active) return;
            device.Start();
            ReportSound(socket,"Enviando la salida de la laptop a la PC · " + device.Rate + " Hz",true);
            var idle = Stopwatch.StartNew();
            while (active && sound == socket) {
                if (socket.Client.Poll(0,SelectMode.SelectRead)) break;
                var data = device.Capture();
                if (data == null) {
                    if (idle.ElapsedMilliseconds > 250) {
                        channel.SendBlock(new byte[AudioPacket.Size]);
                        idle.Restart();
                    }
                    Thread.Sleep(3);
                    continue;
                }
                for (int i=0; i<data.Length/2; i+=AudioPacket.Frames)
                    channel.SendBlock(AudioPacket.Pack(data,i));
                idle.Restart();
            }
            ReportSound(socket,"Audio detenido por la PC.",false);
        }
    }
    void ListenAudio(TcpClient socket, Link channel) {
        int lo,hi,b,d;
        channel.Receive(out lo,out hi,out b,out d);
        int rate = lo | (hi << 16);
        if (rate < 8000 || rate > 192000) throw new FormatException("Frecuencia inválida.");
        using (var device = new AudioDevice(rate)) {
            channel.Send(1,0);
            ReportSound(socket,"Recibiendo audio de la laptop · " + rate + " Hz · Salida predeterminada de Windows",true);
            while (active && sound == socket) {
                var packet = channel.ReceiveBlock(AudioPacket.Size);
                if (active && sound == socket) device.Play(packet,volume);
            }
        }
    }
}




