using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

[ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IMixManager {
    void GetAudioSessionControl(ref Guid id,uint flags,out IntPtr control);
    void GetSimpleAudioVolume(ref Guid id,uint flags,out IntPtr volume);
    void GetSessionEnumerator(out IMixSessions sessions);
}
[ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IMixSessions {
    void GetCount(out int count);
    void GetSession(int index,[MarshalAs(UnmanagedType.IUnknown)] out object control);
}
[ComImport, Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IMixControl {
    void GetState(out int state);
    void GetDisplayName(out IntPtr name);
    void SetDisplayName(IntPtr name,IntPtr context);
    void GetIconPath(out IntPtr path);
    void SetIconPath(IntPtr path,IntPtr context);
    void GetGroupingParam(out Guid id);
    void SetGroupingParam(ref Guid id,IntPtr context);
    void RegisterAudioSessionNotification(IntPtr callback);
    void UnregisterAudioSessionNotification(IntPtr callback);
    void GetSessionIdentifier(out IntPtr id);
    void GetSessionInstanceIdentifier(out IntPtr id);
    void GetProcessId(out uint pid);
}
[ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IMixLevel {
    void SetMasterVolume(float value,IntPtr context);
    void GetMasterVolume(out float value);
    void SetMute([MarshalAs(UnmanagedType.Bool)] bool mute,IntPtr context);
    void GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
}
sealed class MixEntry {
    public string Name;
    public IMixLevel Level;
    public override string ToString() { return Name; }
    public static void Populate(ComboBox list) {
        IDevices devices=null; IDevice output=null; object manager=null;
        IMixSessions sessions=null;
        try {
            devices=(IDevices)new DeviceEnumerator();
            devices.GetDefaultAudioEndpoint(0,1,out output);
            var id=typeof(IMixManager).GUID;
            output.Activate(ref id,23,IntPtr.Zero,out manager);
            ((IMixManager)manager).GetSessionEnumerator(out sessions);
            int count; sessions.GetCount(out count);
            int own;
            using (var process=Process.GetCurrentProcess()) own=process.Id;
            for(int i=0;i<count;i++) {
                object session=null;
                try {
                    sessions.GetSession(i,out session);
                    var control=(IMixControl)session;
                    int state; uint pid;
                    control.GetState(out state);
                    control.GetProcessId(out pid);
                    if (state==2 || pid==own) continue;
                    string name="Sonidos del sistema";
                    if (pid!=0) {
                        using (var p=Process.GetProcessById((int)pid)) name=p.ProcessName+" · "+pid;
                    }
                    list.Items.Add(new MixEntry { Name=name,Level=(IMixLevel)session });
                    session=null;
                } catch (Exception) { /* A session may disappear during enumeration. */ }
                finally { if (session!=null) Marshal.ReleaseComObject(session); }
            }
        } finally {
            if (sessions!=null) Marshal.ReleaseComObject(sessions);
            if (manager!=null) Marshal.ReleaseComObject(manager);
            if (output!=null) Marshal.ReleaseComObject(output);
            if (devices!=null) Marshal.ReleaseComObject(devices);
        }
    }
}

partial class App {
    readonly ComboBox programs=ListControl();
    readonly TrackBar localGain=new TrackBar {Minimum=0,Maximum=100,TickFrequency=10};
    readonly Label localPercent=new Label {TextAlign=ContentAlignment.MiddleCenter};
    readonly CheckBox muted=new CheckBox { Text="Silenciar" };
    bool updatingMix;
    void BuildMix() {
        var page=pages[1];
        Caption(page,"Aplicaciones de este equipo",20,9,360,31,Ink,12,true);
        ActionButton(page,"Actualizar",625,10,133,RefreshMix);
        Put(page,programs,20,52,267,30); Put(page,localGain,303,45,260,46);
        Put(page,localPercent,565,46,76,32); Put(page,muted,650,46,110,33);
        programs.SelectedIndexChanged+=delegate { SelectMix(); };
        localGain.Scroll+=delegate { ChangeMix(false); };
        muted.Click+=delegate { ChangeMix(true); };
        Caption(page,"Señal de la laptop",20,101,220,36,Ink,12,true);
        Put(page,gain,247,101,240,45); Put(page,level,488,106,132,32);
        Put(page,muteStream,625,101,133,35); Style(muteStream,Paper,Ink);
        Put(page,audioStatus,20,148,735,50); audioStatus.ForeColor=Slate;
        Caption(page,"Texto del portapapeles",20,201,540,37,Ink,12,true);
        Put(page,stopText,625,201,133,35); Style(stopText,Paper,Ink);
        Put(page,textStatus,20,248,733,64); textStatus.ForeColor=Slate;
    }
    void ReleaseMix() {
        foreach (MixEntry item in programs.Items) Marshal.ReleaseComObject(item.Level);
        programs.Items.Clear();
    }
    void RefreshMix() {
        ReleaseMix();
        try { MixEntry.Populate(programs); }
        catch (Exception) { status.Text="No se pudo consultar el mezclador local de Windows."; }
        if (programs.Items.Count>0) programs.SelectedIndex=0;
        else SelectMix();
    }
    void SelectMix() {
        var entry=programs.SelectedItem as MixEntry;
        localGain.Enabled=muted.Enabled=entry!=null;
        localPercent.Text="—";
        if (entry==null) return;
        try {
            updatingMix=true;
            float value; bool off;
            entry.Level.GetMasterVolume(out value);
            entry.Level.GetMute(out off);
            localGain.Value=(int)Math.Round(value*100);
            muted.Checked=off;
            localPercent.Text=localGain.Value+" %";
        } catch (Exception) { localGain.Enabled=muted.Enabled=false; }
        finally { updatingMix=false; }
    }
    void ChangeMix(bool silence) {
        var entry=programs.SelectedItem as MixEntry;
        if (entry==null || updatingMix) return;
        try {
            if (silence) entry.Level.SetMute(muted.Checked,IntPtr.Zero);
            else entry.Level.SetMasterVolume(localGain.Value/100f,IntPtr.Zero);
            localPercent.Text=localGain.Value+" %";
        } catch (Exception) { status.Text="La sesión de audio cambió. Pulsa Actualizar."; }
    }
}
