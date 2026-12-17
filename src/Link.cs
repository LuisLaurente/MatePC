using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

class Link {
    public static byte[] RandomBytes() {
        byte[] bytes = new byte[16];
        using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(bytes);
        return bytes;
    }
    static byte[] Sign(byte[] key, string purpose, byte[] data) {
        using (var mac = new HMACSHA256(key)) {
            byte[] prefix = Encoding.ASCII.GetBytes("MatePC/6/" + purpose + "/");
            mac.TransformBlock(prefix, 0, prefix.Length, prefix, 0);
            mac.TransformFinalBlock(data, 0, data.Length);
            return mac.Hash;
        }
    }
    static byte[] Read(Stream stream, int size, int first=-1) {
        var data = new byte[size];
        if (first>=0) data[0]=(byte)first;
        for (int i = first<0 ? 0 : 1; i < size;) {
            int count = stream.Read(data, i, size - i);
            if (count == 0) throw new EndOfStreamException("El otro equipo se desconectó.");
            i += count;
        }
        return data;
    }
    static void Verify(Stream stream, byte[] expected) {
        var actual = Read(stream, expected.Length);
        int diff = 0;
        for (int i = 0; i < actual.Length; i++) diff |= actual[i] ^ expected[i];
        if (diff != 0) throw new InvalidDataException("Revisa el vínculo o la clave y las opciones de ambos equipos.");
    }
    static void Write(Stream stream, byte[] data) { stream.Write(data, 0, data.Length); }
    readonly Stream wire;
    readonly byte[] sendKey, receiveKey, sendMac, receiveMac;
    long sent, received;
    public readonly byte[] AudioKey, ClipboardKey, FileKey;

    public Link(Stream stream, byte[] key, bool host, bool mouse = false, bool audio = false, bool clipboard = false, bool files = false) {
        if (key.Length != 16) throw new InvalidDataException("Clave incompleta.");
        wire = stream;
        byte[] local = RandomBytes();
        Write(wire, local);
        byte[] peer = Read(wire, 16);
        byte[] challenge = new byte[32];
        local.CopyTo(challenge, host ? 0 : 16);
        peer.CopyTo(challenge, host ? 16 : 0);
        var session = Sign(key, (mouse ? "mouse" : "preview") + (audio ? "/audio" : "") +
            (clipboard ? "/clipboard" : "") + (files ? "/files-v2" : ""), challenge);
        if (files) {
            FileKey = Sign(session,"files-channel",challenge);
            Array.Resize(ref FileKey,16);
        }
        if (clipboard) {
            ClipboardKey = Sign(session, "clipboard-channel", challenge);
            Array.Resize(ref ClipboardKey, 16);
        }
        if (audio) {
            AudioKey = Sign(session, "audio-channel", challenge);
            Array.Resize(ref AudioKey, 16);
        }
        string from = host ? "pc" : "laptop", to = host ? "laptop" : "pc";
        Write(wire, Sign(session, from, challenge));
        Verify(wire, Sign(session, to, challenge));
        sendKey = Sign(session, from + "/aes", challenge);
        receiveKey = Sign(session, to + "/aes", challenge);
        sendMac = Sign(session, from + "/mac", challenge);
        receiveMac = Sign(session, to + "/mac", challenge);
    }

    // Block sizes are fixed or taken from an authenticated header. Authenticate sequence, IV and ciphertext before decryption.
    static byte[] Transform(byte[] key, byte[] iv, byte[] block, bool encrypt) {
        using (var aes = Aes.Create()) {
            aes.Mode = CipherMode.CBC;
            aes.Padding = PaddingMode.None;
            using (var op = encrypt ? aes.CreateEncryptor(key, iv) : aes.CreateDecryptor(key, iv))
                return op.TransformFinalBlock(block, 0, block.Length);
        }
    }

    public void Send(int x, int y, int buttons = 0, int wheel = 0) {
        var data = new byte[16];
        BitConverter.GetBytes(x).CopyTo(data, 0);
        BitConverter.GetBytes(y).CopyTo(data, 4);
        BitConverter.GetBytes(buttons).CopyTo(data, 8);
        BitConverter.GetBytes(wheel).CopyTo(data, 12);
        SendBlock(data);
    }

    internal void SendBlock(byte[] data) {
        var frame = new byte[24 + data.Length];
        BitConverter.GetBytes(sent++).CopyTo(frame, 0);
        var iv = RandomBytes();
        iv.CopyTo(frame, 8);
        Transform(sendKey, iv, data, true).CopyTo(frame, 24);
        var packet = new byte[frame.Length + 32];
        frame.CopyTo(packet, 0);
        Sign(sendMac, "frame", frame).CopyTo(packet, frame.Length);
        Write(wire, packet);
    }

    // TLS can hold decrypted bytes even when the socket is not readable.
    // Keep a single pending read while the file worker checks its outgoing queue.
    readonly byte[] prefixByte=new byte[1];
    System.Threading.Tasks.Task<int> pendingRead;
    internal bool WaitForFrame(int milliseconds) {
        if (pendingRead==null) pendingRead=wire.ReadAsync(prefixByte,0,1);
        return pendingRead.Wait(milliseconds);
    }
    internal byte[] ReceiveBlock(int size) {
        int first=-1;
        if (pendingRead!=null) {
            if (pendingRead.Result==0) throw new EndOfStreamException("El otro equipo se desconectó.");
            first=prefixByte[0];
            pendingRead=null;
        }
        var frame = Read(wire, 24 + size,first);
        Verify(wire, Sign(receiveMac, "frame", frame));
        if (BitConverter.ToInt64(frame, 0) != received++) throw new InvalidDataException();
        var iv = new byte[16];
        Array.Copy(frame, 8, iv, 0, 16);
        var block = new byte[size];
        Array.Copy(frame, 24, block, 0, size);
        return Transform(receiveKey, iv, block, false);
    }

    public void Receive(out int x, out int y, out int buttons, out int wheel) {
        var data = ReceiveBlock(16);
        x = BitConverter.ToInt32(data, 0);
        y = BitConverter.ToInt32(data, 4);
        buttons = BitConverter.ToInt32(data, 8);
        wheel = BitConverter.ToInt32(data, 12);
        if (x == Keyboard.Packet) {
            if (!Keyboard.Valid(y, buttons) || wheel != 0) throw new InvalidDataException();
            return;
        }
        if (x < -1 || x > 65535 || y < 0 || y > 65535 || buttons < 0 || buttons > 7 ||
            wheel < -12000 || wheel > 12000) throw new InvalidDataException();
    }
}











