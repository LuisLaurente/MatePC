using System;
using System.Drawing;
using System.IO;
using System.Net.Sockets;
using System.Windows.Forms;

partial class App {
    readonly CheckBox remember=new CheckBox { Bounds=new Rectangle(24,620,220,32) };
    readonly Label trustNote=new Label { Bounds=new Rectangle(245,624,302,43), ForeColor=Color.Turquoise };
    readonly Button forget=new Button { Bounds=new Rectangle(550,619,146,33), Text="Olvidar equipo",BackColor=Color.SlateGray };
    SecureSession secure;
    bool configuringPair;
    string pairedId;

    void SetupPairing() {
        Controls.AddRange(new Control[]{remember,trustNote,forget});
        remember.CheckedChanged+=delegate {
            if (!configuringPair) UpdatePairFields(false);
        };
        forget.Click+=delegate {
            if (active || MessageBox.Show(this,"Se quitará la vinculación local. Para volver a vincular, olvida también el equipo en el otro dispositivo.",
                "¿Olvidar equipo?",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes) return;
            try {
                CancelResume();
                PairStore.Forget(role.SelectedIndex==0);
                LoadPairFields();
                status.Text="Vínculo local eliminado. Usa una clave temporal nueva.";
            } catch (Exception ex) { status.Text="No se pudo eliminar el vínculo. "+ex.Message; }
        };
    }
    void LoadPairFields() {
        bool host=role.SelectedIndex==0;
        configuringPair=true;
        pairedId=null;
        try {
            var key=PairStore.Load(host);
            if (key!=null) {
                try { pairedId=PairStore.Id(key); }
                finally { Array.Clear(key,0,key.Length); }
            }
        } catch (Exception) { pairedId=""; }
        remember.Checked=pairedId!=null;
        remember.Enabled=pairedId!="";
        remember.Text=pairedId==null ? "Recordar equipo" : "Usar vínculo guardado";
        forget.Enabled=pairedId!=null;
        configuringPair=false;
        reconnect.Enabled=watching && remember.Checked && pairedId!="";
        UpdatePairFields(true);
    }
    void UpdatePairFields(bool reset) {
        bool host=role.SelectedIndex==0;
        bool saved=remember.Checked && pairedId!=null;
        secret.ReadOnly=host || saved;
        if (saved) secret.Text=pairedId=="" ? "Vínculo ilegible" : "Vínculo "+pairedId;
        else if (reset || pairedId!=null) secret.Text=host ? Convert.ToBase64String(Link.RandomBytes()) : "";
        trustNote.Text=pairedId=="" ? "Olvida el vínculo para volver a conectar."
            : saved ? "Identidad guardada en Windows."
            : remember.Checked ? "Confirma el código en ambos equipos." : "Solo para esta sesión.";
    }

    // 0 = temporary, 1 = create a new pairing, 2 = use an existing pairing.
    int PairMode() {
        if (!remember.Checked) return 0;
        if (pairedId=="") throw new InvalidDataException("El vínculo no se puede leer. Usa Olvidar equipo.");
        return pairedId==null ? 1 : 2;
    }
    byte[] ConnectionKey(bool host,int mode) {
        if (mode!=2) return Convert.FromBase64String(secret.Text.Trim());
        byte[] key=PairStore.Load(host);
        if (key==null || PairStore.Id(key)!=pairedId) throw new InvalidDataException("El vínculo cambió. Vuelve a seleccionar el rol.");
        return key;
    }
    static int Exchange(Link channel,int value) {
        channel.Send(value,0);
        int other,y,b,d;
        channel.Receive(out other,out y,out b,out d);
        if (y!=0 || b!=0 || d!=0) throw new InvalidDataException("Confirmación inválida.");
        return other;
    }
    void ConfirmPair(Link channel,TcpClient socket,bool host,int mode) {
        if (Exchange(channel,mode)!=mode)
            throw new InvalidDataException("Selecciona la misma opción de vinculación en ambos equipos.");
        if (mode!=1) return;
        var key=Link.RandomBytes();
        try {
            channel.SendBlock(key);
            byte[] peer=channel.ReceiveBlock(16);
            for (int i=0;i<key.Length;i++) key[i]^=peer[i];
            Array.Clear(peer,0,peer.Length);
            string id=PairStore.Id(key);
            socket.ReceiveTimeout=120000;
            bool consent=false;
            Invoke(new Action(delegate {
                if (!active || client!=socket) return;
                if (!Visible) RestoreWindow();
                status.Text="Compara el código de vinculación en ambos equipos.";
                string prompt="Equipo en "+socket.Client.RemoteEndPoint+"\n\nCódigo de vinculación    "+id+
                    "\n\nConfirma solo si el otro equipo muestra el mismo código. Windows guardará el vínculo para futuras sesiones.";
                consent=MessageBox.Show(this,prompt,"¿Recordar este equipo?",MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes;
            }));
            if (Exchange(channel,consent && active ? 1 : 0)!=1 || !consent || !active)
                throw new InvalidDataException("Vinculación cancelada. No se habilitaron las funciones.");
            socket.ReceiveTimeout=5000;
            bool written=false;
            try {
                PairStore.Save(host,key);
                written=true;
                if (Exchange(channel,1)!=1) throw new InvalidDataException("El otro equipo no confirmó el guardado.");
            } catch {
                if (written) PairStore.Forget(host);
                throw;
            }
            BeginInvoke(new Action(delegate {
                if (!active || client!=socket) return;
                secret.Text="Vínculo "+id;
                trustNote.Text="Vínculo guardado en Windows.";
            }));
        } finally { Array.Clear(key,0,key.Length); }
    }
}


