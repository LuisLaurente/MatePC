using System;
using System.Collections.Concurrent;
using System.Drawing;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Windows.Forms;

partial class App {
    readonly CheckBox shareText = new CheckBox { Text = "Compartir texto del portapapeles",
        Bounds = new Rectangle(24,545,410,30) };
    readonly Button stopText = new Button { Text = "Parar texto", Enabled = false, BackColor = Color.SlateGray,
        Bounds = new Rectangle(576,545,120,32) };
    readonly Label textStatus = new Label { Bounds = new Rectangle(24,581,672,38) };
    readonly System.Windows.Forms.Timer textTimer = new System.Windows.Forms.Timer { Interval = 100 };
    volatile TextSession textSession;

    sealed class TextSession {
        public readonly TcpClient Socket;
        public readonly bool Host;
        public readonly BlockingCollection<TextChange> Outgoing = new BlockingCollection<TextChange>(1);
        public TextChange Incoming;
        public uint Sequence;
        public long Version;
        public TextSession(TcpClient socket, bool host) { Socket = socket; Host = host; }
        public void Close() {
            Outgoing.CompleteAdding();
            Socket.Close();
        }
    }

    void SetupText() {
        Controls.AddRange(new Control[] { shareText, stopText, textStatus });
        shareText.CheckedChanged += delegate { TextHint(); };
        stopText.Click += delegate { StopTextSharing(); };
        textTimer.Tick += delegate { SyncText(); };
        FormClosed += delegate { textTimer.Dispose(); };
        TextHint();
    }
    void StopTextSharing() {
        StopRetryOnly();
        StopText("Texto detenido. Reconecta para volver a compartir.");
    }
    void TextHint() {
        textStatus.Text = shareText.Checked
            ? "Las nuevas copias de texto reemplazarán el portapapeles del otro equipo. Evita copiar contraseñas."
            : "Texto desactivado. Para compartir, marca esta opción en ambos equipos.";
    }
    void StopText(string message) {
        textTimer.Stop();
        var session = textSession;
        textSession = null;
        if (session != null) session.Close();
        stopText.Enabled = false;
        textStatus.Text = message;
    }

    void OpenText(bool host, IPAddress ip, byte[] key) {
        if (host && !listener.Server.Poll(5000000,SelectMode.SelectRead))
            throw new TimeoutException("La laptop no abrió el canal de texto.");
        var socket = host ? listener.AcceptTcpClient() : new TcpClient();
        var session = new TextSession(socket,host);
        textSession = session;
        if (!active) { session.Close(); return; }
        if (!host) socket.Connect(ip,Port);
        socket.NoDelay = true;
        socket.SendTimeout = socket.ReceiveTimeout = 5000;
        var channel = secure.Open(socket,key,host);
        Invoke(new Action(delegate {
            if (!active || textSession != session) return;
            session.Sequence = WindowsClipboard.GetClipboardSequenceNumber();
            textStatus.Text = "Texto activo en ambos sentidos. Evita copiar datos privados.";
            stopText.Enabled = true;
            textTimer.Start();
        }));
        ThreadPool.QueueUserWorkItem(delegate {
            try {
                foreach (var change in session.Outgoing.GetConsumingEnumerable())
                    change.Send(channel);
            } catch (Exception) { EndText(session); }
        });
        ThreadPool.QueueUserWorkItem(delegate {
            try {
                long previous = 0;
                while (active && textSession == session) {
                    if (!channel.WaitForFrame(250)) continue;
                    var change = TextChange.Receive(channel);
                    if (change.Version <= previous) throw new System.IO.InvalidDataException();
                    previous = change.Version;
                    Interlocked.Exchange(ref session.Incoming,change);
                }
            } catch (Exception) { EndText(session); }
        });
    }

    void EndText(TextSession session) {
        try {
            BeginInvoke(new Action(delegate {
                if (textSession == session) StopText("Canal de texto cerrado. Reconecta para compartir.");
            }));
        } catch (InvalidOperationException) {}
    }

    void SyncText() {
        var session = textSession;
        if (session == null || !active) return;
        try {
            if (session.Sequence != WindowsClipboard.GetClipboardSequenceNumber()) {
                string value;
                if (!WindowsClipboard.Read(Handle,ref session.Sequence,out value)) return;
                if (value != null && TextChange.Fits(value)) {
                    var change = new TextChange(++session.Version,value);
                    // Only the latest unsent copy matters.
                    TextChange ignored;
                    session.Outgoing.TryTake(out ignored);
                    session.Outgoing.TryAdd(change);
                    textStatus.Text = "Texto activo · Última copia local preparada para enviar.";
                } else {
                    textStatus.Text = "Texto activo · Copia omitida por formato, privacidad o tamaño.";
                    Interlocked.Exchange(ref session.Incoming,null);
                    return;
                }
            }
            var next = Interlocked.Exchange(ref session.Incoming,null);
            // Concurrent copies use a logical clock. The PC wins an exact tie.
            if (next == null || next.Version < session.Version ||
                (next.Version == session.Version && session.Host)) return;
            if (!WindowsClipboard.Write(Handle,ref session.Sequence,next.Text)) {
                Interlocked.CompareExchange(ref session.Incoming,next,null);
                return;
            }
            session.Version = next.Version;
            textStatus.Text = "Texto activo · Texto recibido. Usa Ctrl + V para pegar.";
        } catch (Exception) {
            StopText("No se pudo actualizar el portapapeles. Reconecta para compartir.");
        }
    }
}




