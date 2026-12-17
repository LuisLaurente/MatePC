using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

sealed class Keyboard {
    public const int Packet = -2;
    const int Extended = 1, Up = 2;
    readonly HashSet<int> pressed = new HashSet<int>();
    readonly Action<int,int> emit;
    public Keyboard(Action<int,int> output) { emit = output; }

    // Only messages addressed to the foreground control window.
    public static bool Decode(int message, long param, out int scan, out int flags) {
        scan = (int)((param >> 16) & 255);
        flags = (int)((param >> 24) & Extended);
        if (message == 0x101 || message == 0x105) flags |= Up;
        else if (message != 0x100 && message != 0x104) return false;
        return Valid(scan, flags);
    }

    public static bool Valid(int scan, int flags) {
        return scan > 0 && scan <= 127 && flags >= 0 && flags <= 3;
    }

    public void Apply(int scan, int flags) {
        if (!Valid(scan, flags)) throw new ArgumentException();
        int id = scan | ((flags & Extended) << 8);
        if ((flags & Up) != 0) {
            if (!pressed.Contains(id)) return;
            emit(scan, flags);
            pressed.Remove(id);
        } else {
            emit(scan, flags);
            pressed.Add(id);
        }
    }

    public void Release() {
        foreach (int id in pressed) emit(id & 255, (id >> 8) | Up);
        pressed.Clear();
    }

    [StructLayout(LayoutKind.Sequential)]
    struct KeyInput {
        public ushort vk, scan;
        public uint flags, time;
        public UIntPtr extra;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct MouseInput {
        public int x, y;
        public uint data, flags, time;
        public UIntPtr extra;
    }
    [StructLayout(LayoutKind.Explicit)]
    struct Payload {
        [FieldOffset(0)] public KeyInput key;
        [FieldOffset(0)] public MouseInput mouse;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct Input {
        public uint type;
        public Payload payload;
    }
    [DllImport("user32.dll")]
    static extern uint SendInput(uint count, ref Input input, int size);
    public static int InputSize { get { return Marshal.SizeOf(typeof(Input)); } }
    public static void Send(int scan, int flags) {
        var input = new Input { type = 1 };
        input.payload.key.scan = (ushort)scan;
        input.payload.key.flags = 8u | (uint)flags;
        SendInput(1, ref input, InputSize);
    }
}
