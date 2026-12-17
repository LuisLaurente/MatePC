using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;

static class AudioTests {
    static void Check(bool ok) {
        if (!ok) throw new Exception("Audio test failed");
    }
    static TcpClient Timed(TcpClient socket) {
        socket.NoDelay = true;
        socket.SendTimeout = socket.ReceiveTimeout = 3000;
        return socket;
    }
    static void Connect(TcpClient socket, IPEndPoint endpoint) {
        Timed(socket).Connect(endpoint);
    }
    public static void Run() {
        Check(AudioPacket.ToPcm(-2)==short.MinValue && AudioPacket.ToPcm(2)==short.MaxValue);
        var mono = AudioPacket.Stereo(new short[] {888,-222},1);
        Check(mono.Length==4 && mono[0]==mono[1] && mono[2]==mono[3]);
        var block = AudioPacket.Pack(mono,0);
        Check(AudioPacket.Scale(block,50)[1]==444 && AudioPacket.Scale(block,0)[2]==0);
        Check(AudioPacket.Count(new byte[AudioPacket.Size])==0);
        BitConverter.GetBytes(481).CopyTo(block,0);
        try { AudioPacket.Count(block); Check(false); } catch (InvalidDataException) {}
        var samples = new short[AudioPacket.Frames*2+22];
        for(int i=0;i<samples.Length;i++) samples[i]=(short)(Math.Sin(i*0.0576)*30000);
        var listener = new TcpListener(IPAddress.Loopback,0);
        listener.Start(1);
        var key = Link.RandomBytes();
        var ep = (IPEndPoint)listener.LocalEndpoint;
        try {
            var host = Task.Run(delegate {
                using (var control = Timed(listener.AcceptTcpClient())) {
                    var session = new Link(control.GetStream(),key,true,true,true);
                    using (var audio = Timed(listener.AcceptTcpClient())) {
                        var stream = new Link(audio.GetStream(),session.AudioKey,true);
                        for (int i=0; i<100; i++) {
                            var received = AudioPacket.Scale(stream.ReceiveBlock(AudioPacket.Size),100);
                            for (int j=0;j<received.Length;j++) Check(received[j]==samples[j]);
                            Check(received.Length==960);
                            session.Send(i,0);
                        }
                        var tail = AudioPacket.Scale(stream.ReceiveBlock(AudioPacket.Size),100);
                        Check(tail.Length==22 && tail[21]==samples[981]);
                    }
                    session.Send(777,0);
                }
            });
            using (var control = new TcpClient()) {
                Connect(control,ep);
                var session = new Link(control.GetStream(),key,false,true,true);
                int x,y,b,d;
                using (var audio = new TcpClient()) {
                    Connect(audio,ep);
                    var stream = new Link(audio.GetStream(),session.AudioKey,false);
                    for (int i=0;i<100;i++) {
                        stream.SendBlock(AudioPacket.Pack(samples,0));
                        session.Receive(out x,out y,out b,out d);
                        Check(x==i);
                    }
                    stream.SendBlock(AudioPacket.Pack(samples,480));
                }
                session.Receive(out x,out y,out b,out d);
                Check(x==777);
            }
            host.Wait();
        } finally { listener.Stop(); }
        Console.WriteLine("OK audio conversion, gain, 100 encrypted stereo blocks, independent control and audio stop");
    }
}
