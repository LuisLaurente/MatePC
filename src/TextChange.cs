using System;
using System.IO;
using System.Text;

// Clipboard has its own channel. One authenticated header precedes each padded UTF-8 block.
sealed class TextChange {
    static readonly UTF8Encoding Utf8 = new UTF8Encoding(false,true);
    public const int Limit = 1024 * 1024;
    public readonly long Version;
    public readonly string Text;

    public TextChange(long version, string text) {
        Version = version;
        Text = text;
    }
    public static bool Fits(string value) {
        return !String.IsNullOrEmpty(value) && value.Length <= Limit &&
            value.IndexOf('\0') < 0 && Utf8.GetByteCount(value) <= Limit;
    }
    public void Send(Link link) {
        int length = Utf8.GetByteCount(Text);
        if (length < 1 || length > Limit) throw new InvalidDataException();
        byte[] header = new byte[16];
        BitConverter.GetBytes(Version).CopyTo(header,0);
        BitConverter.GetBytes(length).CopyTo(header,8);
        byte[] body = new byte[(length+15)&~15];
        Utf8.GetBytes(Text,0,Text.Length,body,0);
        link.SendBlock(header);
        link.SendBlock(body);
    }
    public static TextChange Receive(Link link) {
        var header = link.ReceiveBlock(16);
        long version = BitConverter.ToInt64(header,0);
        int length = BitConverter.ToInt32(header,8);
        if (version < 1 || version >= long.MaxValue-1 || length < 1 || length > Limit)
            throw new InvalidDataException();
        string text = Utf8.GetString(link.ReceiveBlock((length+15)&~15),0,length);
        if (text.IndexOf('\0') >= 0) throw new InvalidDataException();
        return new TextChange(version,text);
    }
}
