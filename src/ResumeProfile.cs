using System;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Security.Cryptography;
using System.Text;

// Single opted-in session. A profile never contains a pairing secret.
sealed class ResumeProfile {
    static readonly string Root=UserData.Root;
    static readonly string Location=UserData.Resume;
    static readonly byte[] Purpose=Encoding.ASCII.GetBytes("MatePC/resume/v1");
    public bool Host,Mouse,Audio,Text,Files,Left,Discovery;
    public int Gain,Edge,Monitor,From,To=100,Swap=8,Stop=9;
    public string Pair,Address,Adapter;

    public static string AdapterFor(string address) {
        foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
            foreach (var u in nic.GetIPProperties().UnicastAddresses)
                if (u.Address.ToString()==address) return nic.Id;
        return "";
    }
    public string CurrentHostAddress() {
        foreach (var nic in NetworkInterface.GetAllNetworkInterfaces()) {
            if (nic.Id!=Adapter || nic.OperationalStatus!=OperationalStatus.Up) continue;
            string candidate=null;
            foreach (var u in nic.GetIPProperties().UnicastAddresses) {
                if (!LanDiscovery.Private(u.Address)) continue;
                string ip=u.Address.ToString();
                if (ip==Address) return ip;
                candidate=ip;
            }
            return candidate;
        }
        return null;
    }

    public void Save() {
        Directory.CreateDirectory(Root);
        using (var stream=new MemoryStream())
        using (var writer=new BinaryWriter(stream)) {
            writer.Write(Host); writer.Write(Mouse); writer.Write(Audio);
            writer.Write(Text); writer.Write(Files); writer.Write(Left);
            writer.Write(Discovery); writer.Write(Gain); writer.Write(Pair);
            writer.Write(Address); writer.Write(Adapter);
            writer.Write(Edge); writer.Write(Monitor); writer.Write(From); writer.Write(To);
            writer.Write(Swap); writer.Write(Stop);
            writer.Flush();
            byte[] data=ProtectedData.Protect(stream.ToArray(),Purpose,DataProtectionScope.CurrentUser);
            string tmp=Path.Combine(Root,Guid.NewGuid().ToString("N")+".tmp");
            try {
                File.WriteAllBytes(tmp,data);
                if (File.Exists(Location)) File.Replace(tmp,Location,null);
                else File.Move(tmp,Location);
            } finally { if (File.Exists(tmp)) File.Delete(tmp); }
        }
    }
    public static ResumeProfile Load() {
        if (!File.Exists(Location)) return null;
        if (new FileInfo(Location).Length>8192) throw new InvalidDataException();
        byte[] plain=ProtectedData.Unprotect(File.ReadAllBytes(Location),Purpose,DataProtectionScope.CurrentUser);
        using (var reader=new BinaryReader(new MemoryStream(plain))) {
            var value=new ResumeProfile {
                Host=reader.ReadBoolean(),Mouse=reader.ReadBoolean(),Audio=reader.ReadBoolean(),
                Text=reader.ReadBoolean(),Files=reader.ReadBoolean(),Left=reader.ReadBoolean(),
                Discovery=reader.ReadBoolean(),Gain=reader.ReadInt32(),Pair=reader.ReadString(),
                Address=reader.ReadString(),Adapter=reader.ReadString()
            };
            if (reader.BaseStream.Position<reader.BaseStream.Length) {
                value.Edge=reader.ReadInt32(); value.Monitor=reader.ReadInt32();
                value.From=reader.ReadInt32(); value.To=reader.ReadInt32();
                value.Swap=reader.ReadInt32(); value.Stop=reader.ReadInt32();
                if ((uint)value.Edge>3 || (uint)value.Monitor>15 || (uint)value.From>90 ||
                    value.To>100 || value.To<=value.From || (uint)value.Swap>10 || (uint)value.Stop>10)
                    throw new InvalidDataException();
            } else { value.Edge=value.Left ? 1 : 0; value.Monitor=16; }
            if (value.Gain<0 || value.Gain>100 || !LanDiscovery.Private(IPAddress.Parse(value.Address)))
                throw new InvalidDataException();
            return value;
        }
    }
    public static void Clear() {
        UserData.ClearResume();
    }
}


