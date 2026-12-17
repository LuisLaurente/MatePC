using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using System.Text;
using System.Text.RegularExpressions;

sealed class FileBatch {
    public const int Block = 256*1024, ManifestSize = 16384;
    const long Limit = 4L*1024*1024*1024;
    public readonly List<string> Names = new List<string>();
    public readonly List<long> Sizes = new List<long>();
    public string[] Sources;
    public long Total;
    public bool Desktop;

    void Add(string name,long size) {
        if (String.IsNullOrWhiteSpace(name) || name.Length > 140 ||
            name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
            name.EndsWith(".") || name.EndsWith(" ") ||
            Regex.IsMatch(name,@"\p{Cf}|^(CON|PRN|AUX|NUL|COM[0-9¹²³]|LPT[0-9¹²³]|CONIN\$|CONOUT\$) *(\.|$)",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
            throw new InvalidDataException("Nombre no admitido.");
        if (size < 0 || size > Limit-Total) throw new InvalidDataException("Límite de 4 GiB por envío.");
        if (Names.Exists(n=>String.Equals(n,name,StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException("Elige archivos con nombres diferentes.");
        Names.Add(name);
        Sizes.Add(size);
        Total += size;
    }
    static void ValidateCount(int n) {
        if (n < 1 || n > 32) throw new InvalidDataException("Selecciona de 1 a 32 archivos.");
    }
    public static FileBatch Select(string[] paths) {
        ValidateCount(paths.Length);
        var batch = new FileBatch { Sources=(string[])paths.Clone() };
        foreach (var path in paths) {
            if (!Regex.IsMatch(path,@"^[A-Za-z]:\\") || path.IndexOf(':',2)>=0 ||
                new DriveInfo(path.Substring(0,1)).DriveType == DriveType.Network)
                throw new InvalidDataException("Selecciona archivos locales.");
            var file = new FileInfo(path);
            if (!file.Exists || (file.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new InvalidDataException("Elige archivos normales. No se admiten carpetas ni enlaces.");
            batch.Add(file.Name,file.Length);
        }
        return batch;
    }
    public byte[] Encode() {
        var bytes = new byte[ManifestSize];
        using (var writer = new BinaryWriter(new MemoryStream(bytes),new UTF8Encoding(false,true))) {
            writer.Write(Desktop);
            writer.Write(Names.Count);
            for(int i=0;i<Names.Count;i++) {
                writer.Write(Names[i]);
                writer.Write(Sizes[i]);
            }
        }
        return bytes;
    }
    public static FileBatch Decode(byte[] bytes) {
        var batch = new FileBatch();
        using (var reader = new BinaryReader(new MemoryStream(bytes),new UTF8Encoding(false,true))) {
            batch.Desktop=reader.ReadBoolean();
            int count = reader.ReadInt32();
            ValidateCount(count);
            for (int i=0;i<count;i++) batch.Add(reader.ReadString(),reader.ReadInt64());
        }
        return batch;
    }
    public string Summary {
        get { return String.Format("{0} archivo(s) · {1:N0} bytes",Names.Count,Total); }
    }
}

// A fresh directory per transfer prevents collisions. Publish it only after all authenticated blocks arrive.
sealed class IncomingFiles : IDisposable {
    public static readonly string Root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
        "MatePC","Recibidos");
    readonly string folder;
    public IncomingFiles(bool desktop) {
        string id=Guid.NewGuid().ToString("N");
        if (!desktop) { folder=Path.Combine(Root,id); return; }
        string root=Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        if (String.IsNullOrEmpty(root)) throw new IOException("No se encontró el escritorio local.");
        folder=Path.Combine(root,"MatePC - "+DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+id.Substring(0,8));
    }
    readonly List<string> created = new List<string>();
    readonly List<string> destinations = new List<string>();
    bool committed;

    [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)]
    static extern SafeFileHandle CreateFile(string path,uint access,uint share,IntPtr security,
        uint mode,uint attributes,IntPtr template);

    // The source machine may have downloaded the file. Keep Windows attachment checks enabled.
    static void MarkExternal(string path) {
        using (var handle=CreateFile(path+":Zone.Identifier",0x40000000,0,IntPtr.Zero,2,0,IntPtr.Zero)) {
            if (handle.IsInvalid) throw new IOException("El destino debe admitir la marca de procedencia de Windows (NTFS).");
            using (var stream=new FileStream(handle,FileAccess.Write)) {
                var bytes=Encoding.ASCII.GetBytes("[ZoneTransfer]\r\nZoneId=3\r\n");
                stream.Write(bytes,0,bytes.Length);
            }
        }
    }
    public string Destination { get { return folder; } }
    public FileStream Create(string name) {
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder,Guid.NewGuid().ToString("N")+".part");
        destinations.Add(Path.Combine(folder,name));
        var stream = new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None);
        created.Add(path);
        return stream;
    }
    public string[] Finish() {
        for(int i=0;i<created.Count;i++) {
            string final = destinations[i];
            MarkExternal(created[i]);
            File.Move(created[i],final);
            created[i] = final;
        }
        committed = true;
        return created.ToArray();
    }
    public void Dispose() {
        if (committed) return;
        foreach (var path in created) {
            try { File.Delete(path); } catch (IOException) {} catch (UnauthorizedAccessException) {}
        }
        try { Directory.Delete(folder,false); } catch (IOException) {} catch (UnauthorizedAccessException) {}
    }
}


