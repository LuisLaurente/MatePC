using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Security.Cryptography;
using System.Windows.Forms;

// Only announce a waiting MatePC instance. No device names or session data.
sealed class LanDiscovery : IDisposable {
    const int Port = 48532;
    static readonly byte[] Beacon = Encoding.ASCII.GetBytes("MatePC/4/ready/48531");
    readonly Socket udp = new Socket(AddressFamily.InterNetwork,SocketType.Dgram,ProtocolType.Udp);
    readonly byte[] buffer = new byte[128];
    readonly Stopwatch clock = Stopwatch.StartNew();
    readonly Dictionary<string,long> seen = new Dictionary<string,long>();
    readonly List<Subnet> networks = new List<Subnet>();
    IPEndPoint destination;
    readonly byte[] proofKey;
    readonly IPAddress source;
    public string TrustedIp { get; private set; }
    long verifiedAt;

    sealed class Subnet {
        public IPAddress Local, Broadcast;
        public uint Mask, Prefix;
        public bool Includes(IPAddress ip) {
            return Private(ip) && (Number(ip) & Mask)==Prefix &&
                Number(ip)!=Prefix && !Broadcast.Equals(ip);
        }
    }
    static uint Number(IPAddress ip) {
        var bytes=ip.GetAddressBytes();
        return ((uint)bytes[0]<<24) | ((uint)bytes[1]<<16) | ((uint)bytes[2]<<8) | bytes[3];
    }
    internal static bool Private(IPAddress ip) {
        if (ip.AddressFamily!=AddressFamily.InterNetwork) return false;
        var b=ip.GetAddressBytes();
        return b[0]==10 || (b[0]==172 && b[1]>=16 && b[1]<=31) || (b[0]==192 && b[1]==168);
    }
    static IEnumerable<Subnet> Subnets() {
        foreach (var nic in NetworkInterface.GetAllNetworkInterfaces()) {
            if (nic.OperationalStatus!=OperationalStatus.Up ||
                nic.NetworkInterfaceType==NetworkInterfaceType.Loopback ||
                nic.NetworkInterfaceType==NetworkInterfaceType.Tunnel) continue;
            foreach (var item in nic.GetIPProperties().UnicastAddresses) {
                if (!Private(item.Address) || item.IPv4Mask==null) continue;
                uint mask=Number(item.IPv4Mask);
                if (mask==0 || mask>=0xfffffffeu) continue;
                uint prefix=Number(item.Address)&mask;
                uint end=prefix | ~mask;
                var broadcast=new IPAddress(new byte[]{(byte)(end>>24),(byte)(end>>16),(byte)(end>>8),(byte)end});
                if (!Private(broadcast)) continue;
                yield return new Subnet {Local=item.Address,Mask=mask,Prefix=prefix,Broadcast=broadcast};
            }
        }
    }
    public LanDiscovery(IPAddress host,byte[] key) {
        source=host;
        if (key!=null) {
            using (var mac=new HMACSHA256(key))
                proofKey=mac.ComputeHash(Encoding.ASCII.GetBytes("MatePC/discovery/v1"));
        }
        try {
            networks.AddRange(Subnets());
            udp.Blocking=false;
            if (host==null) {
                udp.ExclusiveAddressUse=true;
                udp.Bind(new IPEndPoint(IPAddress.Any,Port));
            } else {
                var subnet=networks.Find(n=>n.Local.Equals(host));
                if (subnet==null) throw new InvalidOperationException("Usa la IP manual en esta red.");
                udp.EnableBroadcast=true;
                udp.Ttl=1;
                udp.Bind(new IPEndPoint(host,0));
                destination=new IPEndPoint(subnet.Broadcast,Port);
            }
        } catch { udp.Dispose(); throw; }
    }
    // Authenticate the advertised source IP and a fresh nonce without sending a stable device ID.
    byte[] Tag(IPAddress address,byte[] packet) {
        byte[] data=new byte[20];
        address.GetAddressBytes().CopyTo(data,0);
        Array.Copy(packet,Beacon.Length,data,4,16);
        using (var mac=new HMACSHA256(proofKey)) return mac.ComputeHash(data);
    }
    public void Announce() {
        if (proofKey==null) { udp.SendTo(Beacon,destination); return; }
        var packet=new byte[Beacon.Length+48];
        Beacon.CopyTo(packet,0);
        Link.RandomBytes().CopyTo(packet,Beacon.Length);
        Tag(source,packet).CopyTo(packet,Beacon.Length+16);
        udp.SendTo(packet,destination);
    }
    bool IsBeacon(int length) {
        if (length!=Beacon.Length && length!=Beacon.Length+48) return false;
        for(int j=0;j<Beacon.Length;j++) if(buffer[j]!=Beacon[j]) return false;
        return true;
    }
    bool Verified(IPAddress ip,int size) {
        if (proofKey==null || size!=Beacon.Length+48) return false;
        var tag=Tag(ip,buffer);
        int diff=0;
        for(int i=0;i<tag.Length;i++) diff |= tag[i]^buffer[Beacon.Length+16+i];
        return diff==0;
    }
    public List<string> Update() {
        long now=clock.ElapsedMilliseconds;
        if (now-verifiedAt>7000) TrustedIp=null;
        foreach (string ip in new List<string>(seen.Keys))
            if (now-seen[ip]>7000) seen.Remove(ip);
        // Bound the amount of UI work even if the port receives unrelated packets.
        for(int i=0;i<32 && udp.Poll(0,SelectMode.SelectRead);i++) {
            EndPoint sender=new IPEndPoint(IPAddress.Any,0);
            int size;
            try { size=udp.ReceiveFrom(buffer,ref sender); }
            catch(SocketException ex) {
                if (ex.SocketErrorCode==SocketError.MessageSize) continue;
                if (ex.SocketErrorCode==SocketError.WouldBlock) break;
                throw;
            }
            if (!IsBeacon(size)) continue;
            var ip=((IPEndPoint)sender).Address;
            if (networks.Exists(n=>n.Local.Equals(ip)) || !networks.Exists(n=>n.Includes(ip))) continue;
            string name=ip.ToString();
            if (Verified(ip,size)) { TrustedIp=name; verifiedAt=now; }
            if (seen.Count<32 || seen.ContainsKey(name)) seen[name]=now;
        }
        var result=new List<string>(seen.Keys);
        result.Sort(StringComparer.Ordinal);
        return result;
    }
    public void Dispose() {
        if (proofKey!=null) Array.Clear(proofKey,0,proofKey.Length);
        udp.Dispose();
    }
}

partial class App {
    readonly CheckBox discoveryToggle=new CheckBox {
        Checked=true, Bounds=new Rectangle(446,5,253,27), TextAlign=ContentAlignment.MiddleLeft
    };
    readonly Label discoveryNote=new Label { Bounds=new Rectangle(24,34,670,24),ForeColor=Color.Turquoise };
    readonly System.Windows.Forms.Timer discoveryClock=new System.Windows.Forms.Timer();
    LanDiscovery discovery;
    string automaticIp;
    bool manual;
    volatile bool waitingForLaptop;

    void SetupDiscovery() {
        Controls.Add(discoveryToggle);
        Controls.Add(discoveryNote);
        discoveryClock.Tick+=delegate { DiscoveryTick(); };
        address.TextUpdate+=delegate { manual=address.Text.Length!=0; automaticIp=null; };
        address.SelectionChangeCommitted+=delegate { manual=true; automaticIp=null; };
        discoveryToggle.CheckedChanged+=delegate { ConfigureDiscovery(); };
        FormClosed+=delegate { EndDiscovery(); discoveryClock.Dispose(); };
    }
    void EndDiscovery() {
        discoveryClock.Stop();
        if (discovery!=null) discovery.Dispose();
        discovery=null;
        discoveryNote.Text="";
    }
    void ConfigureDiscovery() {
        EndDiscovery();
        bool host=role.SelectedIndex==0;
        discoveryToggle.Text=host ? "Anunciar PC en red local" : "Detectar PC en red local";
        if (!host) {
            string current=address.Text;
            if (current==automaticIp && discoveryToggle.Checked) current="";
            automaticIp=null;
            address.Items.Clear();
            address.Text=current;
        }
        if (!discoveryToggle.Checked) {
            discoveryNote.Text="Detección desactivada. Introduce la IPv4 manualmente.";
            return;
        }
        if (host) {
            discoveryNote.Text="Al iniciar, esta PC se anunciará mientras espera a la laptop.";
            return;
        }
        StartDiscovery(null);
    }
    void StartDiscovery(IPAddress host) {
        try {
            byte[] key=null;
            try {
                if (remember.Checked && !String.IsNullOrEmpty(pairedId)) key=PairStore.Load(host!=null);
                discovery=new LanDiscovery(host,key);
            } finally { if (key!=null) Array.Clear(key,0,key.Length); }
            discoveryClock.Interval=host==null ? 500 : 2000;
            discoveryClock.Start();
            DiscoveryTick();
        } catch (SocketException) { DiscoveryUnavailable(); }
        catch (System.IO.IOException) { DiscoveryUnavailable(); }
        catch (UnauthorizedAccessException) { DiscoveryUnavailable(); }
        catch (CryptographicException) { DiscoveryUnavailable(); }
        catch (NetworkInformationException) { DiscoveryUnavailable(); }
        catch (InvalidOperationException) { DiscoveryUnavailable(); }
        catch (System.Security.SecurityException) { DiscoveryUnavailable(); }
    }
    void DiscoveryUnavailable() {
        EndDiscovery();
        discoveryNote.Text="Detección no disponible. Usa la IPv4 manual. Revisa UDP 48532 en tu red privada.";
    }
    void DiscoveryTick() {
        try {
            if (role.SelectedIndex==0) {
                if (!waitingForLaptop) { EndDiscovery(); return; }
                discovery.Announce();
                discoveryNote.Text="Anunciando la PC en la red local mientras espera la conexión.";
                return;
            }
            var ips=discovery.Update();
            if (!address.DroppedDown) {
                if (automaticIp!=null && !ips.Contains(automaticIp)) {
                    if (address.Text==automaticIp) address.Text="";
                    automaticIp=null;
                }
                string current=address.Text;
                int caret=address.SelectionStart, selection=address.SelectionLength;
                bool changed=address.Items.Count!=ips.Count;
                if (!changed) for(int i=0;i<ips.Count;i++)
                    if (!ips[i].Equals(address.Items[i])) { changed=true; break; }
                if (changed) {
                    address.BeginUpdate();
                    try {
                        address.Items.Clear();
                        address.Items.AddRange(ips.ToArray());
                        address.Text=current;
                        address.Select(caret,selection);
                    } finally { address.EndUpdate(); }
                }
                if (!manual && remember.Checked && discovery.TrustedIp!=null) {
                    automaticIp=discovery.TrustedIp;
                    if (address.Text!=automaticIp) address.Text=automaticIp;
                } else if (!manual && ips.Count==1 && address.Text.Length==0) {
                    automaticIp=ips[0];
                    address.Text=automaticIp;
                }
                if (!manual && ips.Count>1 && automaticIp!=null && discovery.TrustedIp==null) {
                    address.Text="";
                    automaticIp=null;
                }
            }
            discoveryNote.Text=discovery.TrustedIp!=null && remember.Checked ? "Anuncio del equipo vinculado · "+discovery.TrustedIp :
                ips.Count==0 ? "Esperando anuncios de la PC. También puedes escribir su IPv4."
                : ips.Count==1 ? "Una PC disponible. Comprueba la IP y la clave o el vínculo."
                : ips.Count+" PC disponibles. Elige la IPv4 correcta en la lista.";
        } catch (SocketException) { DiscoveryUnavailable(); }
    }
    void BeginConnectionDiscovery(bool host,IPAddress ip) {
        EndDiscovery();
        discoveryToggle.Enabled=false;
        waitingForLaptop=host;
        if (host && discoveryToggle.Checked && !IPAddress.IsLoopback(ip)) StartDiscovery(ip);
    }
}






