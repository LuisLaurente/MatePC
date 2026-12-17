using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

sealed class Setup : Form {
    const string Dll="msi.dll";
    [DllImport(Dll,CharSet=CharSet.Unicode)] static extern int MsiEnumRelatedProducts(string family,int reserved,int index,StringBuilder code);
    [DllImport(Dll,CharSet=CharSet.Unicode)] static extern int MsiGetProductInfo(string code,string name,StringBuilder value,ref int chars);
    [DllImport(Dll,CharSet=CharSet.Unicode)] static extern int MsiInstallProduct(string path,string options);
    [DllImport(Dll,CharSet=CharSet.Unicode)] static extern int MsiConfigureProductEx(string code,int level,int state,string options);
    [DllImport(Dll)] static extern int MsiSetInternalUI(int level,ref IntPtr owner);
    static readonly string Folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Programs","MatePC");
    static readonly string Program=Path.Combine(Folder,"MatePC.exe");
    readonly Button apply=new Button(),remove=new Button(),exit=new Button();
    readonly Label info=new Label();
    readonly CheckBox erase=new CheckBox();
    string product;
    bool finished,busy;
    static readonly Color Ink=Color.FromArgb(21,39,61);

    [STAThread] static int Main() {
        Application.EnableVisualStyles();
        try {
            bool first;
            using (var guard=new Mutex(false,@"Local\MatePC.Setup."+User(),out first)) {
                if (!first) throw new InvalidOperationException("Ya hay un instalador abierto.");
                using (var window=new Setup()) Application.Run(window);
            }
            return 0;
        } catch(Exception ex) {
            MessageBox.Show(ex.Message,"MatePC",MessageBoxButtons.OK,MessageBoxIcon.Error);
            return 1;
        }
    }
    static string User() {
        using (var user=System.Security.Principal.WindowsIdentity.GetCurrent()) return user.User.Value;
    }
    static void RequireFramework() {
        using (var key=Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full"))
            if (key==null || Convert.ToInt32(key.GetValue("Release",0))<528040)
                throw new InvalidOperationException("MatePC necesita .NET Framework 4.8.");
    }
    static string Installed() {
        var code=new StringBuilder(39);
        int result=MsiEnumRelatedProducts(Release.Family,0,0,code);
        if (result==259) return null;
        if (result!=0) throw new Win32Exception(result);
        return code.ToString();
    }
    static Version VersionOf(string id) {
        var value=new StringBuilder(256);
        int size=value.Capacity;
        int result=MsiGetProductInfo(id,"VersionString",value,ref size);
        if (result!=0) throw new Win32Exception(result);
        return new Version(value.ToString());
    }
    static bool Running() {
        EventWaitHandle signal;
        if (!EventWaitHandle.TryOpenExisting(@"Local\MatePC.Show."+User(),out signal)) return false;
        signal.Dispose();
        return true;
    }
    void Add(Control control,string title,int x,int y,int w,int h) {
        control.Text=title;
        control.SetBounds(x,y,w,h);
        Controls.Add(control);
    }
    void ButtonStyle(Button button,Color bg,Color fg) {
        button.FlatStyle=FlatStyle.Flat;
        button.FlatAppearance.BorderSize=0;
        button.BackColor=bg; button.ForeColor=fg;
        button.Cursor=Cursors.Hand;
    }
    Setup() {
        RequireFramework();
        Text="MatePC · Instalación";
        Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        Font=new Font("Segoe UI",10);
        AutoScaleMode=AutoScaleMode.Dpi;
        AutoScaleDimensions=new SizeF(96,96);
        ClientSize=new Size(618,430);
        StartPosition=FormStartPosition.CenterScreen;
        FormBorderStyle=FormBorderStyle.FixedDialog;
        MaximizeBox=false;
        BackColor=Color.White;
        ForeColor=Ink;
        var title=new Label { BackColor=Ink, ForeColor=Color.Turquoise, Font=new Font("Segoe UI",18,FontStyle.Bold),
            TextAlign=ContentAlignment.MiddleLeft };
        Add(title,"   MatePC    /    "+Release.Label,0,0,618,76);
        product=Installed();
        bool repair=product==Release.Product;
        bool newer=product!=null && VersionOf(product)>new Version(Release.Version);
        string heading=product==null ? "Instalar para este usuario" : "Versión instalada   "+VersionOf(product);
        Add(new Label {Font=new Font(Font,FontStyle.Bold)},heading,24,99,570,27);
        Add(new TextBox {ReadOnly=true,BorderStyle=BorderStyle.None,BackColor=Color.White},Folder,24,136,568,31);
        Add(info,newer ? "Hay una versión más reciente. Utiliza el instalador correspondiente." :
            "Se creará un acceso en el menú Inicio. Los vínculos y las preferencias se conservan. Puedes activar el inicio con Windows desde la aplicación.\r\n\r\nCierra MatePC en la bandeja antes de continuar.",24,172,568,112);
        Add(erase,"Al desinstalar, borrar los vínculos y el perfil de reconexión locales",24,286,571,51);
        erase.Visible=product!=null && !newer;
        Add(apply,product==null ? "Instalar" : repair ? "Reparar" : "Actualizar",431,358,163,44);
        ButtonStyle(apply,Color.Turquoise,Ink);
        Add(remove,"Desinstalar",24,358,147,44);
        ButtonStyle(remove,Color.MistyRose,Color.DarkRed);
        remove.Visible=product!=null && !newer;
        apply.Enabled=!newer;
        Add(exit,"Cerrar",295,358,126,44);
        ButtonStyle(exit,Color.AliceBlue,Ink);
        exit.Click+=delegate { Close(); };
        remove.Click+=delegate { Execute(true); };
        apply.Click+=delegate {
            if (!finished) Execute(false);
            else {
                try { Process.Start(new ProcessStartInfo(Program){WorkingDirectory=Folder}); Close(); }
                catch(Exception ex) { info.Text=ex.Message; }
            }
        };
        FormClosing+=delegate(object sender,FormClosingEventArgs e) {
            if (busy && e.CloseReason==CloseReason.UserClosing) e.Cancel=true;
        };
    }

    int Install() {
        string temp=Path.Combine(Path.GetTempPath(),"MatePC-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        string path=Path.Combine(temp,"MatePC.msi");
        try {
            using (var input=Assembly.GetExecutingAssembly().GetManifestResourceStream("MatePC.msi"))
            using (var output=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                input.CopyTo(output);
            string flags=product==Release.Product ? "REINSTALL=ALL REINSTALLMODE=vomus" : "";
            return MsiInstallProduct(path,flags);
        } finally {
            try { File.Delete(path); Directory.Delete(temp,false); }
            catch(IOException) {} catch(UnauthorizedAccessException) {}
        }
    }
    void Execute(bool uninstall) {
        if (busy) return;
        if (Running()) {
            info.Text="MatePC sigue abierto. Haz clic derecho en su icono junto al reloj, elige Salir de MatePC y vuelve a intentarlo.";
            return;
        }
        if (uninstall && MessageBox.Show(this,erase.Checked ?
            "¿Desinstalar y eliminar las credenciales y la reconexión de este usuario? También afectan a la versión portátil. Se conservarán los archivos recibidos." :
            "¿Desinstalar MatePC conservando los vínculos y el perfil de reconexión?",
            Text,MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes) return;
        bool purge=uninstall && erase.Checked;
        busy=true;
        remove.Enabled=apply.Enabled=exit.Enabled=erase.Enabled=false;
        info.Text="Windows Installer está procesando la solicitud…";
        info.Refresh();
        IntPtr owner=Handle;
        try {
            if (Installed()!=product) throw new InvalidOperationException("La instalación cambió. Vuelve a abrir el instalador.");
            if (product==null && (File.Exists(Program) || File.Exists(Path.Combine(Folder,"README.md"))))
                throw new IOException("Hay archivos en la ruta de instalación que no pertenecen a este paquete. No se han reemplazado.");
            int previous=MsiSetInternalUI(3,ref owner);
            int result;
            try { result=uninstall ? MsiConfigureProductEx(product,0,2,"REMOVE=ALL") : Install(); }
            finally { MsiSetInternalUI(previous,ref owner); }
            if (result!=0 && result!=3010) throw new Win32Exception(result);
            finished=true;
            erase.Visible=remove.Visible=false;
            apply.Visible=!uninstall && result==0;
            apply.Text="Abrir";
            info.Text=uninstall ? "MatePC se desinstaló. Los archivos recibidos se conservaron." :
                "MatePC está instalado. Puedes abrirlo aquí o desde el menú Inicio.";
            if (purge) {
                try {
                    UserData.ClearResume();
                    PairStore.Forget(false); PairStore.Forget(true);
                    info.Text+=" Se eliminaron los vínculos y el perfil locales.";
                } catch (Exception ex) { info.Text+=" No se pudo completar la limpieza. "+ex.Message; }
            }
            if (result==3010) info.Text+=" Reinicia Windows para terminar.";
        } catch(Exception ex) { info.Text=ex.Message; }
        finally { busy=false; remove.Enabled=apply.Enabled=exit.Enabled=erase.Enabled=true; }
    }
}


