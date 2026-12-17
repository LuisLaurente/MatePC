using System;
using System.IO;

static class AudioPacket {
    // 10 ms at 48 kHz plus a fixed-size header. Zero frames means idle.
    public const int Frames = 480, Size = 16 + Frames * 4;
    public static short ToPcm(float value) {
        return (short)Math.Max(-32768,Math.Min(32767,value*32768));
    }
    public static short[] Stereo(short[] input, int channels) {
        if (channels == 2) return input;
        var output = new short[input.Length / channels * 2];
        for (int i=0, j=0; i<input.Length; i+=channels,j+=2) {
            output[j] = input[i];
            output[j+1] = input[i+(channels == 1 ? 0 : 1)];
        }
        return output;
    }
    public static byte[] Pack(short[] samples, int offset) {
        int count = Math.Min(Frames, samples.Length/2-offset);
        var block = new byte[Size];
        BitConverter.GetBytes(count).CopyTo(block,0);
        Buffer.BlockCopy(samples,offset*4,block,16,count*4);
        return block;
    }
    public static int Count(byte[] block) {
        int count = BitConverter.ToInt32(block,0);
        if (count < 0 || count > Frames) throw new InvalidDataException("Paquete de audio inválido.");
        return count;
    }
    public static short[] Scale(byte[] block, int volume) {
        var samples = new short[Count(block)*2];
        Buffer.BlockCopy(block,16,samples,0,samples.Length*2);
        for (int i=0; i<samples.Length; i++) samples[i] = (short)(samples[i]*volume/100);
        return samples;
    }
}
