using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

static class PairStore {
    static readonly string Root=Path.Combine(UserData.Root,"Trust");
    static string Location(bool host) {
        return Path.Combine(Root,host ? "laptop.bin" : "pc.bin");
    }
    static byte[] Purpose(bool host) {
        return Encoding.ASCII.GetBytes(host ? "MatePC/v1/host" : "MatePC/v1/client");
    }
    public static bool Exists(bool host) { return File.Exists(Location(host)); }
    public static byte[] Load(bool host) {
        string path=Location(host);
        if (!File.Exists(path)) return null;
        if (new FileInfo(path).Length>8192) throw new InvalidDataException();
        byte[] data=ProtectedData.Unprotect(File.ReadAllBytes(path),Purpose(host),DataProtectionScope.CurrentUser);
        if (data.Length!=16) throw new InvalidDataException();
        return data;
    }
    public static void Save(bool host,byte[] key) {
        Directory.CreateDirectory(Root);
        string temp=Path.Combine(Root,Guid.NewGuid().ToString("N")+".tmp");
        try {
            var protectedKey=ProtectedData.Protect(key,Purpose(host),DataProtectionScope.CurrentUser);
            File.WriteAllBytes(temp,protectedKey);
            File.Move(temp,Location(host)); // Never silently replace an existing pairing.
        } finally { if (File.Exists(temp)) File.Delete(temp); }
    }
    public static void Forget(bool host) {
        if (Exists(host)) File.Delete(Location(host));
    }
    public static string Id(byte[] key) {
        using (var sha=SHA256.Create()) {
            var bytes=sha.ComputeHash(key);
            return BitConverter.ToString(bytes,0,3).Replace("-","")+"-"+BitConverter.ToString(bytes,3,3).Replace("-","");
        }
    }
}

