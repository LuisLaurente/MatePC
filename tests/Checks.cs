using System;
using System.Drawing;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;

class Checks {
    static void Check(bool ok) { if (!ok) throw new Exception("Assertion failed"); }
    static void Pair(int mismatch) {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        try {
            using (var laptop = new TcpClient()) {
                laptop.Connect((IPEndPoint)listener.LocalEndpoint);
                using (var pc = listener.AcceptTcpClient()) {
                    pc.ReceiveTimeout = laptop.ReceiveTimeout = 3000;
                    byte[] key = Link.RandomBytes();
                    var task = Task.Run(delegate {
                        try {
                            var sender = new Link(pc.GetStream(), key, true, true, mismatch == 3);
                            Check(mismatch == 0);
                            int x,y,b,w;
                            sender.Receive(out x,out y,out b,out w);
                            Check(x==1920 && y==1080);
                            sender.Send(0, 1000, 3, -120);
                            sender.Send(Keyboard.Packet, 30, 0);
                            sender.Send(Keyboard.Packet, 30, 2);
                            sender.Send(-1, 0);
                            pc.GetStream().Write(new byte[72], 0, 72);
                        } catch (InvalidDataException) { Check(mismatch != 0); }
                    });
                    try {
                        var receiver = new Link(laptop.GetStream(), mismatch == 1 ? Link.RandomBytes() : key, false, mismatch != 2);
                        Check(mismatch == 0);
                        receiver.Send(1920,1080);
                        int x,y,b,w;
                        receiver.Receive(out x,out y,out b,out w);
                        Check(x==0 && y==1000 && b==3 && w == -120);
                        receiver.Receive(out x,out y,out b,out w);
                        Check(x == Keyboard.Packet && y == 30 && b == 0);
                        receiver.Receive(out x,out y,out b,out w);
                        Check(x == Keyboard.Packet && y == 30 && b == 2);
                        receiver.Receive(out x,out y,out b,out w);
                        Check(x == -1 && b==0);
                        try { receiver.Receive(out x,out y,out b,out w); Check(false); }
                        catch (InvalidDataException) {}
                    } catch (InvalidDataException) { Check(mismatch != 0); }
                    task.Wait();
                }
            }
        } finally { listener.Stop(); }
    }

    static int Main() {
        try {
            Check(Keyboard.InputSize == (IntPtr.Size == 8 ? 40 : 28));
            int scan,flags;
            Check(Keyboard.Decode(0x100,0x1e0001,out scan,out flags) && scan == 30 && flags == 0);
            Check(Keyboard.Decode(0x105,0xc1380001L,out scan,out flags) && scan == 56 && flags == 3);
            Check(!Keyboard.Decode(0x102,0x1e0001,out scan,out flags));
            Check(!Keyboard.Valid(0,0) && !Keyboard.Valid(30,4));
            var events = new System.Collections.Generic.List<int>();
            var keys = new Keyboard((s,f) => events.Add(s * 10 + f));
            keys.Apply(29,1);
            keys.Apply(42,0);
            keys.Apply(30,0);
            keys.Apply(30,0);
            keys.Apply(30,2);
            keys.Release();
            keys.Release();
            keys.Apply(42,2);
            Check(events.Count == 7 && events.Contains(293) && events.Contains(422) && events[4]==302);
            Console.WriteLine("OK scan codes, extended keys, autorepeat, Ctrl and Shift release");
            Pair(0); Pair(1); Pair(2); Pair(3);
            AudioTests.Run();
            Console.WriteLine("OK encrypted loopback, buttons, wheel, invalid signature, wrong key and mode");
            foreach (bool left in new bool[] {true,false}) {
                var r = new Rectangle(-1920,-200,1920,1080);
                var bridge = new Bridge(r,left,2560,1440);
                var point = new Point(left ? -1920 : -1,879);
                Check(bridge.AtEdge(point) && !bridge.AtEdge(Point.Empty));
                bridge.Enter(point);
                Check(bridge.Y == 1439);
                bridge.Move(left ? 50 : -50,0,true);
                Check(bridge.Away);
                bridge.Move(left ? 1 : -1,0,false);
                Check(!bridge.Away && r.Contains(bridge.ReturnPoint) && bridge.ReturnPoint.Y==879);
            }
            foreach (Side edge in new[]{Side.Top,Side.Bottom}) {
                var a=new Rectangle(-1000,-800,1000,800);
                var path=new Bridge(a,edge,1920,1080,20,80);
                int border=edge==Side.Top ? a.Top : a.Bottom-1;
                Check(!path.AtEdge(new Point(-801,border)) && !path.AtEdge(new Point(-200,border)));
                Check(path.AtEdge(new Point(-800,border)));
                path.Enter(new Point(-201,border));
                Check(path.X==1919);
                path.Move(0,edge==Side.Top ? 5 : -5,false);
                Check(!path.Away && path.ReturnPoint.X==-201 && a.Contains(path.ReturnPoint));
            }
            Console.WriteLine("OK vertical edges and partial intervals");
            Console.WriteLine("OK left and right edges, negative coordinates, scaling, drag and return");
            return 0;
        } catch(Exception ex) { Console.WriteLine(ex); return 1; }
    }
}



