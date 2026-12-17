using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Only the explicit checkbox changes this per-user shortcut.
static class LoginShortcut {
    const string Description="MatePC · Inicio de sesión";
    const string Args="--tray";
    static string Location {
        get {
            string directory=Environment.GetFolderPath(Environment.SpecialFolder.Startup);
            if (String.IsNullOrEmpty(directory) || !Directory.Exists(directory))
                throw new IOException("No se encontró la carpeta Inicio del usuario.");
            string installed=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Programs","MatePC","MatePC.exe");
            return Path.Combine(directory,String.Equals(Application.ExecutablePath,installed,StringComparison.OrdinalIgnoreCase)
                ? "MatePC - Inicio.lnk" : "MatePC.lnk");
        }
    }
    static object Member(object obj,string property,BindingFlags flags,params object[] args) {
        return obj.GetType().InvokeMember(property,flags,null,obj,args);
    }
    static string Read(object obj,string name) {
        return Convert.ToString(Member(obj,name,BindingFlags.GetProperty));
    }
    static void Set(object obj,string name,string value) {
        Member(obj,name,BindingFlags.SetProperty,value);
    }
    public static bool Configure(bool? enable) {
        string path=Location;
        bool exists=File.Exists(path);
        if (!exists && enable!=true) return false;
        object shell=null,shortcut=null;
        try {
            shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell",true));
            shortcut=Member(shell,"CreateShortcut",BindingFlags.InvokeMethod,path);
            if (exists && (Read(shortcut,"Description")!=Description || Read(shortcut,"Arguments")!=Args))
                throw new IOException("Ya hay otro acceso directo llamado MatePC en Inicio.");
            if (!enable.HasValue)
                return String.Equals(Read(shortcut,"TargetPath"),Application.ExecutablePath,StringComparison.OrdinalIgnoreCase);
            if (!enable.Value) {
                File.Delete(path);
                return false;
            }
            // Switching between portable and installed builds must not silently create two logon entries.
            string other=Path.Combine(Path.GetDirectoryName(path),Path.GetFileName(path)=="MatePC.lnk"
                ? "MatePC - Inicio.lnk" : "MatePC.lnk");
            bool replace=false;
            if (File.Exists(other)) {
                object previous=Member(shell,"CreateShortcut",BindingFlags.InvokeMethod,other);
                try {
                    replace=Read(previous,"Description")==Description && Read(previous,"Arguments")==Args;
                    if (replace && MessageBox.Show("Ya se inicia otra copia de MatePC desde\n"+
                        Read(previous,"TargetPath")+"\n\n¿Usar esta versión en su lugar al iniciar Windows?",
                        "Cambiar inicio automático",MessageBoxButtons.YesNo,MessageBoxIcon.Question,
                        MessageBoxDefaultButton.Button2)!=DialogResult.Yes) return false;
                } finally { Marshal.FinalReleaseComObject(previous); }
            }
            Set(shortcut,"TargetPath",Application.ExecutablePath);
            Set(shortcut,"WorkingDirectory",Application.StartupPath);
            Set(shortcut,"Arguments",Args);
            Set(shortcut,"Description",Description);
            Member(shortcut,"Save",BindingFlags.InvokeMethod);
            if (!File.Exists(path)) throw new IOException("No se creó el acceso directo.");
            if (replace) {
                try { File.Delete(other); }
                catch { if (!exists) File.Delete(path); throw; }
            }
            return true;
        } finally {
            if (shortcut!=null) Marshal.FinalReleaseComObject(shortcut);
            if (shell!=null) Marshal.FinalReleaseComObject(shell);
        }
    }
}


