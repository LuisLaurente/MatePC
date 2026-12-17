using System;
using System.Collections.Specialized;
using System.Drawing;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Windows.Forms;

partial class App {
    readonly CheckBox shareFiles=new CheckBox { Text="Archivos",Bounds=new Rectangle(575,381,120,30) };
    readonly Panel filePanel=new Panel { Bounds=new Rectangle(22,192,676,181),Visible=false,
        BackColor=Color.FromArgb(32,48,70),AllowDrop=true };
    readonly Label fileStatus=new Label { Bounds=new Rectangle(10,6,654,24), AutoEllipsis=true, UseMnemonic=false };
    readonly ListBox fileNames=new ListBox { Bounds=new Rectangle(10,33,654,62),HorizontalScrollbar=true };
    readonly TextBox folder=new TextBox { Bounds=new Rectangle(10,95,654,24),ReadOnly=true };
    readonly ProgressBar fileProgress=new ProgressBar { Bounds=new Rectangle(10,125,654,8) };
    readonly Button sendCopy=FileButton("Enviar copia",10), acceptFiles=FileButton("Aceptar",178),
        cancelFiles=FileButton("Cancelar",346), copyAgain=FileButton("Copiar recibidos",514);
    volatile TcpClient fileSocket;
    FileSession transfers;
    bool receivingDesktop;
    string[] lastFiles;
    static Button FileButton(string title,int x) {
        return new Button { Text=title, Bounds=new Rectangle(x,139,150,33),Enabled=false,BackColor=Color.SlateGray };
    }
    void SetupFiles() {

        Controls.Add(shareFiles);
        Controls.Add(filePanel);
        filePanel.Controls.AddRange(new Control[] {fileStatus,fileNames,folder,fileProgress,
            sendCopy,acceptFiles,cancelFiles,copyAgain});
        folder.Text=IncomingFiles.Root;
        fileStatus.Text="Activa Archivos en ambos equipos. Copia archivos o arrástralos aquí.";
        shareFiles.CheckedChanged+=delegate { filePanel.Visible=shareFiles.Checked; Invalidate(); };
        sendCopy.Click+=delegate {
            try {
                var selection=Clipboard.GetFileDropList();
                string[] paths=new string[selection.Count];
                selection.CopyTo(paths,0);
                OfferFiles(paths);
            } catch(Exception) { fileStatus.Text="No se pudo leer la selección. Vuelve a copiar."; }
        };
        foreach (Control area in new Control[] { filePanel,fileNames,fileStatus,folder }) {
            area.AllowDrop=true;
            area.DragEnter+=delegate(object sender,DragEventArgs e) {
                if (sendCopy.Enabled && e.Data.GetDataPresent(DataFormats.FileDrop,false)) e.Effect=DragDropEffects.Copy;
            };
            area.DragDrop+=delegate(object sender,DragEventArgs e) {
                var paths=e.Data.GetData(DataFormats.FileDrop,false) as string[];
                if (paths!=null) OfferFiles(paths);
            };
        }
        acceptFiles.Click+=delegate {
            if (transfers==null) return;
            acceptFiles.Enabled=false;
            transfers.Approve();
            fileStatus.Text="Recibiendo…";
        };
        cancelFiles.Click+=delegate {
            if (transfers==null) return;
            acceptFiles.Enabled=cancelFiles.Enabled=false;
            transfers.CancelTransfer();
        };
        copyAgain.Click+=delegate { CopyReceived(); };
    }
    void CopyReceived() {
        if (lastFiles==null) return;
        var files=new StringCollection();
        files.AddRange(lastFiles);
        try {
            Clipboard.SetFileDropList(files);
            if (textSession!=null) textSession.Sequence=WindowsClipboard.GetClipboardSequenceNumber();
            fileStatus.Text="Archivos listos. Usa Ctrl+V en la carpeta de destino.";
        } catch(Exception) { fileStatus.Text="Archivos guardados. Pulsa Copiar recibidos para reintentar."; }
    }
    void ShowBatch(FileBatch batch,string path,bool incoming) {
        fileNames.Items.Clear();
        foreach(string name in batch.Names) fileNames.Items.Add(name);
        folder.Text=path;
        fileProgress.Value=0;
        Page(2);
        receivingDesktop=incoming && batch.Desktop;
        fileStatus.Text=(incoming ? (batch.Desktop ? "Recibir en el escritorio · " : "Solicitud de recepción · ") : "Esperando aceptación · ")+batch.Summary;
        if (incoming && !Visible) {
            Notify("Solicitud de archivos. Abre MatePC para revisar y aceptar o cancelar.");
        } else if (receivingDesktop) {
            if (pad!=null) pad.ReturnForDrop();
            if (WindowState==FormWindowState.Minimized) WindowState=FormWindowState.Normal;
            BringToFront();
            Activate();
            cancelFiles.Focus();
        }
        sendCopy.Enabled=copyAgain.Enabled=false;
        cancelFiles.Enabled=true;
        acceptFiles.Enabled=incoming;
    }
    bool OfferFiles(string[] paths,bool desktop=false) {
        if (!active || transfers==null || !sendCopy.Enabled || transfers.Busy) return false;
        try {
            var batch=FileBatch.Select(paths);
            batch.Desktop=desktop;
            if (!transfers.Queue(batch)) return false;
            ShowBatch(batch,desktop ? "Escritorio del otro equipo" : "Destino en el otro equipo",false);
            return true;
        } catch(Exception e) { fileStatus.Text=e.Message; }
        return false;
    }
    void FilesUI(TcpClient socket, Action action) {
        try { BeginInvoke(new Action(delegate { if (active && fileSocket==socket) action(); })); }
        catch(InvalidOperationException) {}
    }
    void CloseFiles() {
        var socket=fileSocket;
        fileSocket=null;
        if (socket!=null) socket.Close();
    }
    void ResetFiles(string message) {
        RemoveDrop();
        receivingDesktop=false;
        transfers=null;
        sendCopy.Enabled=cancelFiles.Enabled=acceptFiles.Enabled=copyAgain.Enabled=false;
        lastFiles=null;
        fileProgress.Value=0;
        fileNames.Items.Clear();
        folder.Text=IncomingFiles.Root;
        fileStatus.Text=message;
    }
    void OpenFiles(bool host,IPAddress ip,byte[] key) {
        if (host && !listener.Server.Poll(5000000,SelectMode.SelectRead))
            throw new TimeoutException("No se abrió el canal de archivos.");
        var socket=host ? listener.AcceptTcpClient() : new TcpClient();
        fileSocket=socket;
        if (!active) { CloseFiles(); return; }
        if (!host) socket.Connect(ip,Port);
        socket.NoDelay=true;
        socket.SendTimeout=socket.ReceiveTimeout=15000;
        var channel=secure.Open(socket,key,host);
        int previous=-1;
        var session=new FileSession(channel,
            (batch,path)=>FilesUI(socket,()=>ShowBatch(batch,path,true)),
            (operation,percent)=>{
                if (previous==percent) return;
                previous=percent;
                FilesUI(socket,delegate {
                    fileProgress.Value=percent;
                    fileStatus.Text=operation+" · "+percent+" %";
                });
            },
            (message,paths)=>FilesUI(socket,delegate {
                acceptFiles.Enabled=cancelFiles.Enabled=false;
                sendCopy.Enabled=true;
                fileStatus.Text=message;
                if (paths!=null) {
                    lastFiles=paths;
                    if (!receivingDesktop) CopyReceived();
                }
                receivingDesktop=false;
                copyAgain.Enabled=lastFiles!=null;
            }));
        FilesUI(socket,delegate {
            transfers=session;
            sendCopy.Enabled=true;
            fileStatus.Text=mouse.Checked ? "Arrastra aquí o a la franja del borde compartido para copiar al otro equipo."
                : "Copia archivos y pulsa Enviar copia o arrástralos aquí.";
        });
        ThreadPool.QueueUserWorkItem(delegate {
            try { session.Run(); }
            catch(Exception ex) {
                string reason=ex.GetBaseException().Message;
                FilesUI(socket,()=>ResetFiles("Archivos desconectados. Reconecta. "+reason));
            } finally { socket.Close(); }
        });
    }
}





