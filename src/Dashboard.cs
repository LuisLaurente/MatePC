using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

partial class App {
    static readonly Color Ink=Color.FromArgb(21,39,61), Mint=Color.FromArgb(54,229,194),
        Slate=Color.FromArgb(74,96,119), Paper=Color.FromArgb(240,244,248);
    readonly Panel[] pages=new Panel[4];
    readonly Button[] nav=new Button[4];
    readonly string[] sections={"Pantallas","Audio y texto","Archivos","Preferencias"};
    readonly Label pageTitle=new Label(), connection=new Label(), latency=new Label(), mapNote=new Label();
    readonly MonitorMap map=new MonitorMap();
    readonly ComboBox monitor=ListControl(), side=ListControl(), spanFrom=ListControl(), spanTo=ListControl(),
        swapKey=ListControl(), stopKey=ListControl();
    readonly System.Windows.Forms.Timer dashboardClock=new System.Windows.Forms.Timer { Interval=250 };
    bool syncing;
    volatile bool online;
    volatile int rtt=-1;
    Arrangement layout;
    static ComboBox ListControl() { return new ComboBox { DropDownStyle=ComboBoxStyle.DropDownList, FlatStyle=FlatStyle.Flat }; }
    static void Put(Control parent,Control c,int x,int y,int w,int h) {
        parent.Controls.Add(c);
        c.SetBounds(x,y,w,h);
    }
    static Label Caption(Control parent,string value,int x,int y,int w,int h,Color color,float size=9,bool bold=false) {
        var c=new Label { Text=value,ForeColor=color,TextAlign=ContentAlignment.MiddleLeft,
            Font=new Font("Segoe UI",size,bold ? FontStyle.Bold : FontStyle.Regular) };
        Put(parent,c,x,y,w,h);
        return c;
    }
    static void Style(Button button,Color bg,Color fg) {
        button.FlatStyle=FlatStyle.Flat;
        button.FlatAppearance.BorderSize=0;
        button.BackColor=bg; button.ForeColor=fg;
        button.Cursor=Cursors.Hand;
    }
    static Button ActionButton(Control parent,string title,int x,int y,int w,Action action) {
        var c=new Button {Text=title};
        Style(c,Paper,Ink); Put(parent,c,x,y,w,32);
        c.Click+=delegate { action(); };
        return c;
    }
    void Page(int index) {
        for(int i=0;i<4;i++) {
            pages[i].Visible=i==index;
            Style(nav[i],i==index ? Color.FromArgb(35,67,85) : Ink,i==index ? Mint : Color.WhiteSmoke);
        }
        pageTitle.Text=sections[index];
        if (index==1) RefreshMix();
        map.Invalidate();
    }
    void SetupDashboard() {
        SuspendLayout();
        BackColor=Paper; ForeColor=Ink;
        AutoScroll=true;
        AutoScrollMinSize=new Size(1024,684);
        var area=Screen.FromPoint(Cursor.Position).WorkingArea;
        ClientSize=new Size(Math.Min(1024,area.Width-20),Math.Min(684,area.Height-48));
        StartPosition=FormStartPosition.CenterScreen;
        var bar=new Panel {BackColor=Ink,ForeColor=Color.White};
        Put(this,bar,0,0,196,684);
        Caption(bar,"MatePC",17,19,174,38,Mint,15,true);
        Caption(bar,"ESCRITORIO LOCAL",19,56,170,24,Color.LightSteelBlue,8,true);
        Put(this,pageTitle,220,12,430,47);
        pageTitle.Font=new Font("Segoe UI",19,FontStyle.Bold);
        pageTitle.TextAlign=ContentAlignment.MiddleLeft;
        Put(this,connection,665,20,205,30);
        connection.TextAlign=ContentAlignment.MiddleRight;
        connection.Font=new Font(Font,FontStyle.Bold);
        Put(this,latency,876,20,120,30);
        latency.TextAlign=ContentAlignment.MiddleRight;
        for(int i=0;i<4;i++) {
            int target=i;
            nav[i]=new Button { Text="   "+sections[i],TextAlign=ContentAlignment.MiddleLeft };
            Put(bar,nav[i],9,111+i*53,178,44);
            nav[i].Click+=delegate { Page(target); };
            pages[i]=new Panel { BackColor=Color.White };
            Put(this,pages[i],220,259,780,331);
        }
        Caption(bar,"ATAJOS DE CONTROL",17,461,166,25,Color.LightSteelBlue,8,true);
        var hotkeys=Caption(bar,"",17,488,172,108,Color.White,9);
        Caption(bar,"Windows   /   "+Release.Label,18,627,170,30,Color.LightSteelBlue);
        var connect=new Panel { BackColor=Color.White };
        Put(this,connect,220,68,780,125);
        Caption(connect,"Este equipo",16,9,142,22,Slate,9,true);
        Caption(connect,"IPv4 de la PC",173,9,172,22,Slate,9,true);
        Caption(connect,"Clave o vínculo",356,9,254,22,Slate,9,true);
        Put(connect,role,16,36,145,30);
        Put(connect,address,173,36,170,30);
        Put(connect,secret,356,36,256,30);
        Put(connect,start,629,29,135,41);
        start.Font=new Font(Font,FontStyle.Bold);
        Put(connect,discoveryToggle,16,80,247,31);
        Put(connect,discoveryNote,270,74,492,48);
        discoveryNote.ForeColor=Slate;
        discoveryNote.Font=new Font("Segoe UI",9);
        discoveryNote.TextAlign=ContentAlignment.MiddleLeft;
        var permissions=new Panel {BackColor=Color.FromArgb(223,233,242)};
        Put(this,permissions,220,201,780,48);
        mouse.Text="Mouse y teclado"; audio.Text="Audio de laptop";
        shareText.Text="Portapapeles";
        Put(permissions,mouse,18,7,198,34); Put(permissions,audio,225,7,196,34);
        Put(permissions,shareText,426,7,182,34); Put(permissions,shareFiles,626,7,146,34);
        BuildMap();
        BuildMix();
        var files=pages[2];
        Caption(files,"Transferencias",27,12,690,34,Ink,13,true);
        Caption(files,"Activa Archivos antes de conectar. Arrastra archivos al panel o envía una copia del Explorador.",
            27,50,730,41,Slate,10);
        Put(files,filePanel,45,103,690,188);
        filePanel.BackColor=Paper;
        foreach(var button in new[]{sendCopy,acceptFiles,cancelFiles,copyAgain}) Style(button,Ink,Color.White);
        Style(acceptFiles,Mint,Ink);
        var prefs=pages[3];
        Caption(prefs,"Equipo de confianza",22,12,500,34,Ink,13,true);
        Put(prefs,remember,22,51,232,32); Put(prefs,trustNote,260,47,342,46);
        trustNote.ForeColor=Slate;
        Put(prefs,forget,608,48,150,36); Style(forget,Paper,Ink);
        Put(prefs,reconnect,22,96,350,31);
        Caption(prefs,"Reutiliza los permisos elegidos al conectar.",380,95,375,33,Slate);
        Caption(prefs,"Atajos de teclado",22,168,500,32,Ink,13,true);
        foreach(var list in new[]{swapKey,stopKey}) {
            for(int i=1;i<=11;i++) list.Items.Add("F"+i);
            list.SelectedIndexChanged+=delegate {
                hotkeys.Text="Cambiar de equipo\nCtrl + Alt + "+swapKey.Text+"\n\nDetener sesión\nCtrl + Alt + "+stopKey.Text;
            };
        }
        swapKey.SelectedIndex=8; stopKey.SelectedIndex=9;
        Caption(prefs,"Cambiar desde la PC",22,201,230,28,Slate,10,true);
        Caption(prefs,"Detener en este equipo",411,201,284,28,Slate,10,true);
        Caption(prefs,"Ctrl + Alt +",22,231,96,31,Ink,11); Put(prefs,swapKey,126,234,118,32);
        Caption(prefs,"Ctrl + Alt +",411,231,96,31,Ink,11); Put(prefs,stopKey,515,234,118,32);
        Caption(prefs,"Configura los atajos antes de iniciar. El cambio de equipo requiere el control del mouse.",22,271,730,43,Slate);
        Put(this,status,223,599,771,65); status.ForeColor=Ink; status.TextAlign=ContentAlignment.MiddleLeft;
        status.UseMnemonic=false;
        dashboardClock.Tick+=delegate {
            string state=paused ? "En pausa" : retryWaiting ? "Reconectando" :
                !active ? "Sin conexión" : online ? (ControlPaused ? "Control en pausa" : "Conectado") : waitingForLaptop ? "Esperando laptop" : "Conectando";
            connection.Text="●  "+state;
            connection.ForeColor=online ? Color.Teal : Slate;
            latency.Text=online && rtt>=0 ? rtt+" ms  RTT" : "— ms";
            map.Connected=online;
            map.Preview=online && !mouse.Checked;
            map.Position=System.Threading.Volatile.Read(ref position);
            if (Visible && pages[0].Visible) map.Invalidate();
            UpdateTray();
        };
        dashboardClock.Start();
        FormClosed+=delegate { dashboardClock.Dispose(); ReleaseMix(); };
        role.EnabledChanged+=delegate { EditLayout(); };
        start.TextChanged+=delegate { Style(start,start.Text=="Iniciar" ? Mint : Ink,start.Text=="Iniciar" ? Ink : Color.White); };
        Style(start,Mint,Ink);
        Page(0);
        ResumeLayout();
    }
}



