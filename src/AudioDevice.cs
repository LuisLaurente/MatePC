using System;
using System.Runtime.InteropServices;

// WASAPI interfaces in native vtable order.
[ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
class DeviceEnumerator {}

[ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IDevices {
    void EnumAudioEndpoints(int flow, uint mask, out IntPtr collection);
    void GetDefaultAudioEndpoint(int flow, int role, out IDevice device);
}
[ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IDevice {
    void Activate(ref Guid iid, uint context, IntPtr parameters, [MarshalAs(UnmanagedType.IUnknown)] out object instance);
}
[ComImport, Guid("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAudioClient {
    void Initialize(int mode, uint flags, long duration, long period, IntPtr format, IntPtr session);
    void GetBufferSize(out uint frames);
    void GetStreamLatency(out long latency);
    void GetCurrentPadding(out uint padding);
    void IsFormatSupported(int mode, IntPtr format, out IntPtr closest);
    void GetMixFormat(out IntPtr format);
    void GetDevicePeriod(out long normal, out long minimum);
    void Start();
    void Stop();
    void Reset();
    void SetEventHandle(IntPtr handle);
    void GetService(ref Guid id, [MarshalAs(UnmanagedType.IUnknown)] out object service);
}

[ComImport, Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface ICapture {
    void GetBuffer(out IntPtr samples, out uint frames, out uint flags, IntPtr position, IntPtr clock);
    void ReleaseBuffer(uint frames);
    void GetNextPacketSize(out uint frames);
}

[ComImport, Guid("F294ACFC-3146-4483-A7BF-ADDCA7C260E2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IRender {
    void GetBuffer(uint frames, out IntPtr samples);
    void ReleaseBuffer(uint frames, uint flags);
}

sealed class AudioDevice : IDisposable {
    IAudioClient client;
    object service;
    bool started;
    uint capacity;
    int channels, bits;
    public int Rate { get; private set; }

    public AudioDevice(int playbackRate) {
        IDevices devices = null;
        IDevice output = null;
        IntPtr format = IntPtr.Zero;
        try {
            devices = (IDevices)new DeviceEnumerator();
            devices.GetDefaultAudioEndpoint(0, 1, out output);
            var id = typeof(IAudioClient).GUID;
            object instance;
            output.Activate(ref id,23,IntPtr.Zero,out instance);
            client=(IAudioClient)instance;
            if (playbackRate == 0) {
                client.GetMixFormat(out format);
                channels = Marshal.ReadInt16(format,2);
                Rate = Marshal.ReadInt32(format,4);
                bits = Marshal.ReadInt16(format,14);
                int tag = (ushort)Marshal.ReadInt16(format);
                if (tag == 65534) tag = Marshal.ReadInt32(format,24);
                if (channels < 1 || channels > 8 || Rate < 8000 || Rate > 192000 ||
                    !((tag == 3 && bits == 32) || (tag == 1 && bits == 16)))
                    throw new NotSupportedException("Formato no compatible. Usa salida estéreo de 48 kHz.");
                client.Initialize(0, 0x20000, 1000000, 0, format, IntPtr.Zero);
                id = typeof(ICapture).GUID;
            } else {
                Rate = playbackRate;
                // PCM16 stereo. Shared mode lets Windows adapt to the PC output rate.
                format = Marshal.AllocCoTaskMem(18);
                Marshal.WriteInt16(format,0,1);
                Marshal.WriteInt16(format,2,2);
                Marshal.WriteInt32(format,4,Rate);
                Marshal.WriteInt32(format,8,Rate*4);
                Marshal.WriteInt16(format,12,4);
                Marshal.WriteInt16(format,14,16);
                Marshal.WriteInt16(format,16,0);
                client.Initialize(0, 0x80000000, 1000000, 0, format, IntPtr.Zero);
                id = typeof(IRender).GUID;
            }
            client.GetBufferSize(out capacity);
            client.GetService(ref id, out service);
        } catch { Dispose(); throw; }
        finally {
            Marshal.FreeCoTaskMem(format);
            if (output != null) Marshal.ReleaseComObject(output);
            if (devices != null) Marshal.ReleaseComObject(devices);
        }
    }

    public void Start() {
        client.Start();
        started = true;
    }

    public short[] Capture() {
        var reader = (ICapture)service;
        uint frames, flags;
        reader.GetNextPacketSize(out frames);
        if (frames == 0) return null;
        IntPtr ptr;
        reader.GetBuffer(out ptr, out frames, out flags, IntPtr.Zero, IntPtr.Zero);
        try {
            var pcm = new short[frames * channels];
            if ((flags & 2) == 0) {
                if (bits == 16) Marshal.Copy(ptr,pcm,0,pcm.Length);
                else {
                    var floats = new float[pcm.Length];
                    Marshal.Copy(ptr,floats,0,pcm.Length);
                    for (int i=0; i<pcm.Length; i++) pcm[i] = AudioPacket.ToPcm(floats[i]);
                }
            }
            return AudioPacket.Stereo(pcm,channels);
        } finally { reader.ReleaseBuffer(frames); }
    }

    public void Play(byte[] block, int volume) {
        int frames = AudioPacket.Count(block);
        if (frames == 0) return;
        uint queued;
        client.GetCurrentPadding(out queued);
        if (queued + frames > capacity || queued > Rate * 0.06) return;
        var writer = (IRender)service;
        IntPtr ptr;
        // Leave a short cushion for scheduling jitter after startup or silence.
        if (queued == 0) {
            uint lead = Math.Min((uint)(Rate/50),capacity-(uint)frames);
            if (lead > 0) {
                writer.GetBuffer(lead,out ptr);
                writer.ReleaseBuffer(lead,2);
            }
        }
        var samples = AudioPacket.Scale(block, volume);
        writer.GetBuffer((uint)frames,out ptr);
        try { Marshal.Copy(samples,0,ptr,samples.Length); }
        finally { writer.ReleaseBuffer((uint)frames,0); }
        if (!started) Start();
    }

    public void Dispose() {
        if (started) {
            try { client.Stop(); } catch (COMException) {}
            started = false;
        }
        if (service != null) Marshal.ReleaseComObject(service);
        if (client != null) Marshal.ReleaseComObject(client);
        service = client = null;
    }
}


