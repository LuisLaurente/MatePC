using System;
using System.Runtime.InteropServices;

// Only the initial COM methods used by this probe are declared, in vtable order.
[ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
class DeviceEnumerator {}

[ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IDevices {
    void EnumAudioEndpoints(int flow, uint mask, out IntPtr collection);
    void GetDefaultAudioEndpoint(int flow, int role, out IDevice device);
}
[ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IDevice {
    void Activate(ref Guid iid, uint context, IntPtr parameters, [MarshalAs(UnmanagedType.Interface)] out IAudioClient client);
}
[ComImport, Guid("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAudioClient {
    void Initialize(int mode, uint flags, long duration, long period, IntPtr format, IntPtr session);
    void GetBufferSize(out uint frames);
    void GetStreamLatency(out long latency);
    void GetCurrentPadding(out uint padding);
    void IsFormatSupported(int mode, IntPtr format, out IntPtr closest);
    void GetMixFormat(out IntPtr format);
}

class AudioProbe {
    [STAThread]
    static int Main() {
        IDevices devices = null;
        IDevice output = null;
        IAudioClient client = null;
        IntPtr format = IntPtr.Zero;
        string step = "Enumerar dispositivos";
        try {
            devices = (IDevices)new DeviceEnumerator();
            step = "Buscar la salida multimedia predeterminada";
            devices.GetDefaultAudioEndpoint(0, 1, out output);
            step = "Activar WASAPI";
            var id = typeof(IAudioClient).GUID;
            output.Activate(ref id, 23, IntPtr.Zero, out client);
            step = "Consultar la mezcla";
            client.GetMixFormat(out format);
            Console.WriteLine("Salida multimedia predeterminada: {0} Hz, {1} canales, {2} bits.",
                Marshal.ReadInt32(format,4), Marshal.ReadInt16(format,2), Marshal.ReadInt16(format,14));
            step = "Inicializar loopback compartido";
            const uint Loopback = 0x20000;
            client.Initialize(0, Loopback, 1000000, 0, format, IntPtr.Zero);
            uint frames;
            client.GetBufferSize(out frames);
            Console.WriteLine("OK WASAPI loopback. Buffer de {0} cuadros. Captura sin iniciar.", frames);
            return 0;
        } catch(Exception ex) {
            Console.Error.WriteLine("{0} (0x{1:X8}): {2}", step, ex.HResult, ex.Message);
            return 1;
        } finally {
            Marshal.FreeCoTaskMem(format);
            if (client != null) Marshal.ReleaseComObject(client);
            if (output != null) Marshal.ReleaseComObject(output);
            if (devices != null) Marshal.ReleaseComObject(devices);
        }
    }
}
