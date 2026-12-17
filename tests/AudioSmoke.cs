using System;

class AudioSmoke {
    [STAThread]
    static int Main() {
        try {
            using (var input = new AudioDevice(0)) {
                Console.WriteLine("Loopback ready at {0} Hz (not started)",input.Rate);
                foreach (var rate in new int[] {input.Rate,44100}) {
                    using (var output = new AudioDevice(rate)) {
                        var zero = AudioPacket.Pack(new short[960],0);
                        output.Play(zero,0);
                        System.Threading.Thread.Sleep(50);
                        Console.WriteLine("OK silent WASAPI playback at {0} Hz",rate);
                    }
                }
            }
            return 0;
        } catch(Exception e) { Console.WriteLine(e); return 1; }
    }
}
