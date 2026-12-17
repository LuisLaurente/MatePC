using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

partial class App {
    void BuildMap() {
        var page=pages[0];
        Put(page,map,16,14,748,174);
        Put(page,mapNote,16,189,748,37);
        mapNote.TextAlign=ContentAlignment.MiddleLeft;
        mapNote.Font=new Font("Segoe UI",9);
        Caption(page,"Monitor de salida",16,225,184,22,Slate,9,true);
        Caption(page,"Laptop",205,225,140,22,Slate,9,true);
        Caption(page,"Desde",363,225,90,22,Slate,9,true);
        Caption(page,"Hasta",467,225,90,22,Slate,9,true);
        Put(page,monitor,16,251,173,30); Put(page,side,205,251,141,30);
        Put(page,spanFrom,363,251,89,30); Put(page,spanTo,467,251,89,30);
        side.Items.AddRange(new object[]{"Derecha","Izquierda","Abajo","Arriba"});
        for(int i=0;i<10;i++) { spanFrom.Items.Add((i*10)+" %"); spanTo.Items.Add(((i+1)*10)+" %"); }
        ActionButton(page,"Pantallas Windows",575,247,189,delegate {
            try { Process.Start("ms-settings:display"); }
            catch(Exception ex) { status.Text=ex.Message; }
        });
        Caption(page,"La línea verde marca el tramo de cruce. Para mover los monitores físicos, usa Pantallas Windows.",
            16,285,748,37,Slate);
        monitor.SelectedIndexChanged+=delegate { if (!syncing && monitor.SelectedIndex>=0) ChooseScreen(monitor.SelectedIndex,layout.Edge); };
        side.SelectedIndexChanged+=delegate {
            if (!syncing) {
                var next=(Side)side.SelectedIndex;
                ChooseScreen(layout.Outer(next),next);
            }
        };
        spanFrom.SelectedIndexChanged+=delegate {
            if (syncing) return;
            layout.Start=spanFrom.SelectedIndex*10;
            layout.End=Math.Max(layout.Start+10,layout.End);
            RenderLayout();
        };
        spanTo.SelectedIndexChanged+=delegate {
            if (syncing) return;
            layout.End=(spanTo.SelectedIndex+1)*10;
            layout.Start=Math.Min(layout.Start,layout.End-10);
            RenderLayout();
        };
        map.Choose=ChooseScreen;
        map.PointMoved=p=>System.Threading.Volatile.Write(ref position,p);
        Activated+=delegate {
            if (role.SelectedIndex==0 && role.Enabled && layout!=null) RefreshScreens();
        };
    }
    void ChooseScreen(int index,Side edge) {
        layout.Edge=edge; layout.Index=index;
        RenderLayout();
    }
    void RefreshScreens() {
        var updated=Arrangement.Local(true);
        if (layout!=null) {
            updated.Edge=layout.Edge;
            updated.Start=layout.Start; updated.End=layout.End;
            int match=Array.IndexOf(updated.Pc,layout.ScreenArea);
            updated.Index=match<0 ? updated.Outer(updated.Edge) : match;
        }
        layout=updated;
        RenderLayout();
    }
    void EditLayout() {
        bool host=role.SelectedIndex==0;
        map.Host=host;
        map.Editable=monitor.Enabled=side.Enabled=spanFrom.Enabled=spanTo.Enabled=host && role.Enabled;
        stopKey.Enabled=role.Enabled;
        swapKey.Enabled=host && role.Enabled;
    }
    void RenderLayout() {
        syncing=true;
        try {
            EditLayout();
            map.Plan=layout;
            monitor.Items.Clear();
            for(int i=0;i<layout.Pc.Length;i++) monitor.Items.Add("Monitor "+(i+1));
            monitor.SelectedIndex=layout.Index;
            side.SelectedIndex=(int)layout.Edge;
            spanFrom.SelectedIndex=layout.Start/10;
            spanTo.SelectedIndex=layout.End/10-1;
            mapNote.ForeColor=layout.Blocked ? Color.Firebrick : Slate;
            mapNote.Text=layout.Blocked ? "Ese tramo comunica dos pantallas de Windows. Elige un borde exterior o acorta el tramo."
                : !map.Host ? "La PC define el cruce. Al conectar se muestra la disposición recibida."
                : "Arrastra la laptop en el dibujo o selecciona el monitor, el lado y el tramo de paso.";
            map.Invalidate();
        } finally { syncing=false; }
    }
    void ExchangeLayout(Link channel,bool host) {
        if (host) {
            int w,h,b,d;
            channel.Receive(out w,out h,out b,out d);
            if (w<64 || h<64) throw new System.IO.InvalidDataException();
            layout.Notebook=new Size(w,h);
            channel.SendBlock(layout.Encode());
        } else {
            channel.Send(laptop.Width,laptop.Height);
            var remote=Arrangement.Decode(channel.ReceiveBlock(272),laptop.Size);
            Invoke(new Action(delegate { if (active) { layout=remote; RenderLayout(); } }));
        }
    }
    void Measure(long sent) {
        int sample=(int)Math.Min(11000,(Stopwatch.GetTimestamp()-sent)*1000L/Stopwatch.Frequency);
        rtt=rtt<0 ? sample : (3*rtt+sample+2)/4;
    }
}

