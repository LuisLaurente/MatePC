using System;
using System.Runtime.InteropServices;

// Use only native Unicode text. Never deserialize arbitrary clipboard objects.
static class WindowsClipboard {
    [DllImport("user32.dll")] public static extern uint GetClipboardSequenceNumber();
    [DllImport("user32.dll")] static extern bool OpenClipboard(IntPtr owner);
    [DllImport("user32.dll")] static extern bool CloseClipboard();
    [DllImport("user32.dll")] static extern bool IsClipboardFormatAvailable(uint format);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern uint RegisterClipboardFormat(string name);
    [DllImport("user32.dll")] static extern IntPtr GetClipboardData(uint format);
    [DllImport("user32.dll")] static extern bool EmptyClipboard();
    [DllImport("user32.dll")] static extern IntPtr SetClipboardData(uint format, IntPtr data);
    [DllImport("kernel32.dll")] static extern IntPtr GlobalAlloc(uint flags, UIntPtr size);
    [DllImport("kernel32.dll")] static extern IntPtr GlobalLock(IntPtr memory);
    [DllImport("kernel32.dll")] static extern bool GlobalUnlock(IntPtr memory);
    [DllImport("kernel32.dll")] static extern UIntPtr GlobalSize(IntPtr memory);
    [DllImport("kernel32.dll")] static extern IntPtr GlobalFree(IntPtr memory);

    const uint UnicodeText=13, FileDrop=15;
    static readonly uint[] Permissions = {
        RegisterClipboardFormat("CanUploadToCloudClipboard"),
        RegisterClipboardFormat("CanIncludeInClipboardHistory")
    };
    static readonly uint[] Skip = {
        FileDrop, RegisterClipboardFormat("ExcludeClipboardContentFromMonitorProcessing"),
        RegisterClipboardFormat("Clipboard Viewer Ignore")
    };

    static bool Restricted(uint format) {
        if (format == 0 || !IsClipboardFormatAvailable(format)) return false;
        var data = GetClipboardData(format);
        if (data == IntPtr.Zero || GlobalSize(data).ToUInt64() < 4) return true;
        var ptr = GlobalLock(data);
        if (ptr == IntPtr.Zero) return true;
        try { return Marshal.ReadInt32(ptr) != 1; }
        finally { GlobalUnlock(data); }
    }

    // A busy clipboard is retried on the next tick. The baseline skips pre-session text.
    public static bool Read(IntPtr owner, ref uint sequence, out string text) {
        text = null;
        if (!OpenClipboard(owner)) return false;
        try {
            if (!IsClipboardFormatAvailable(UnicodeText)) return true;
            foreach (uint id in Skip)
                if (id != 0 && IsClipboardFormatAvailable(id)) return true;
            foreach (uint id in Permissions)
                if (Restricted(id)) return true;
            IntPtr data = GetClipboardData(UnicodeText);
            if (data == IntPtr.Zero) return true;
            ulong count = GlobalSize(data).ToUInt64()/2;
            if (count == 0) return true;
            if (count > TextChange.Limit+128) { text = ""; return true; }
            IntPtr ptr = GlobalLock(data);
            if (ptr == IntPtr.Zero) return true;
            try {
                string value = Marshal.PtrToStringUni(ptr,(int)count);
                int end = value.IndexOf('\0');
                text = end < 0 ? value : value.Substring(0,end);
            } finally { GlobalUnlock(data); }
            return true;
        } finally {
            sequence = GetClipboardSequenceNumber();
            CloseClipboard();
        }
    }

    public static bool Write(IntPtr owner, ref uint sequence, string text) {
        if (!OpenClipboard(owner)) return false;
        try {
            if (sequence != GetClipboardSequenceNumber()) return false;
            var chars = (text+"\0").ToCharArray();
            IntPtr data = GlobalAlloc(2,(UIntPtr)(uint)(chars.Length*2));
            if (data == IntPtr.Zero) throw new OutOfMemoryException();
            try {
                var ptr = GlobalLock(data);
                if (ptr == IntPtr.Zero) throw new InvalidOperationException();
                try { Marshal.Copy(chars,0,ptr,chars.Length); }
                finally { GlobalUnlock(data); }
                if (!EmptyClipboard() || SetClipboardData(UnicodeText,data)==IntPtr.Zero)
                    throw new InvalidOperationException();
                data = IntPtr.Zero; // Windows owns the block after SetClipboardData.
                sequence = GetClipboardSequenceNumber();
                return true;
            } finally { if (data != IntPtr.Zero) GlobalFree(data); }
        } finally { CloseClipboard(); }
    }
}

