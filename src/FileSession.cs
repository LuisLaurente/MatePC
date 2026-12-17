using System;
using System.IO;

using System.Threading;

sealed class FileSession {
    const int Offer=1, Wait=2, Accept=3, Cancel=4, Chunk=5, OK=6, Commit=7;

    readonly Link channel;
    readonly Action<FileBatch,string> review;
    readonly Action<string,int> progress;
    readonly Action<string,string[]> done;
    readonly object gate=new object();
    FileBatch queued;
    int busy;
    volatile int choice;
    public bool Busy { get { return Volatile.Read(ref busy)!=0; } }
    public FileSession(Link link,Action<FileBatch,string> ask,
        Action<string,int> update,Action<string,string[]> complete) {
        channel=link; review=ask; progress=update; done=complete;
    }
    public bool Queue(FileBatch batch) {
        lock (gate) {
            if (Busy) return false;
            Volatile.Write(ref busy,1);
            choice=Wait;
            queued=batch;
            return true;
        }
    }
    public void Approve() { choice=Accept; }
    public void CancelTransfer() { choice=Cancel; }
    int Read() {
        int code,y,b,w;
        channel.Receive(out code,out y,out b,out w);
        if (y!=0 || b!=0 || w!=0) throw new InvalidDataException();
        return code;
    }
    static void Require(bool ok) { if (!ok) throw new InvalidDataException("Mensaje de archivos inesperado."); }
    void Finish(string message,string[] files=null) {
        done(message,files);
        Volatile.Write(ref busy,0);
    }
    public void Run() {
        while (true) {
            FileBatch batch;
            lock (gate) { batch=queued; queued=null; }
            if (batch!=null) { Send(batch); continue; }
            if (!channel.WaitForFrame(50)) continue;
            Require(Read()==Offer);
            var offer = FileBatch.Decode(channel.ReceiveBlock(FileBatch.ManifestSize));
            lock (gate) {
                batch=queued;
                queued=null;
                Volatile.Write(ref busy,1);
            }
            if (batch!=null) {
                // A local offer arrived while polling. Send it to resolve the collision symmetrically.

                SendOffer(batch);
                Finish("Dos envíos simultáneos. Reintenta uno a la vez.");
                continue;
            }
            choice=Wait;
            Receive(offer);
        }
    }
    void SendOffer(FileBatch batch) {
        channel.Send(Offer,0);
        channel.SendBlock(batch.Encode());
    }
    void Send(FileBatch batch) {
        SendOffer(batch);
        int response=Read();
        if (response==Offer) {
            FileBatch.Decode(channel.ReceiveBlock(FileBatch.ManifestSize));
            Finish("Dos envíos simultáneos. Reintenta uno a la vez.");
            return;
        }
        while (response==Wait) {
            Thread.Sleep(200);
            channel.Send(choice==Cancel ? Cancel : Wait,0);
            response=Read();
        }
        if (response==Cancel) { Finish("Envío rechazado o cancelado."); return; }
        Require(response==Accept);
        long completed=0;

        for(int i=0;i<batch.Names.Count;i++) {
            using (var input=new FileStream(batch.Sources[i],FileMode.Open,FileAccess.Read,FileShare.Read)) {
                if (input.Length!=batch.Sizes[i]) throw new IOException("Cambió el tamaño del archivo.");
                while (input.Position<input.Length) {
                    if (choice==Cancel) { Abort(); return; }
                    int length=(int)Math.Min(input.Length-input.Position,FileBatch.Block);
                    var block=new byte[(length+15)&~15];
                    for (int j=0;j<length;) {
                        int n=input.Read(block,j,length-j);
                        if (n==0) throw new EndOfStreamException();
                        j+=n;
                    }

                    channel.Send(Chunk,0);
                    channel.SendBlock(block);
                    response=Read();
                    if (response==Cancel) { Finish("El receptor canceló."); return; }
                    Require(response==OK);
                    completed+=length;
                    progress("Enviando", (int)(completed*100/batch.Total));
                }
            }
        }
        if (choice==Cancel) { Abort(); return; }
        channel.Send(Commit,0);
        response=Read();
        Require(response==OK || response==Cancel);
        Finish(response==OK ? "Envío completado." : "El receptor canceló.");
    }
    void Abort() {
        channel.Send(Cancel,0);
        Require(Read()==Cancel);
        Finish("Envío cancelado.");
    }
    void Receive(FileBatch batch) {
        using (var target=new IncomingFiles(batch.Desktop)) {
            review(batch,target.Destination);
            channel.Send(Wait,0);
            while (true) {
                int code=Read();
                Require(code==Wait || code==Cancel);
                int answer=code==Cancel ? Cancel : choice;
                channel.Send(answer,0);
                if (answer==Cancel) { Finish("Recepción cancelada."); return; }
                if (answer==Accept) break;
            }
            long completed=0;
            for(int i=0;i<batch.Names.Count;i++) {
                using (var output=target.Create(batch.Names[i])) {
                    while (output.Position<batch.Sizes[i]) {
                        int code=Read();
                        if (code==Cancel) { CancelReceive(); return; }
                        Require(code==Chunk);
                        int length=(int)Math.Min(batch.Sizes[i]-output.Position,FileBatch.Block);
                        byte[] data=channel.ReceiveBlock((length+15)&~15);
                        if (choice==Cancel) { CancelReceive(); return; }

                        output.Write(data,0,length);
                        completed+=length;
                        progress("Recibiendo",(int)(completed*100/batch.Total));
                        channel.Send(OK,0);
                    }
                }
            }
            int final=Read();
            Require(final==Commit || final==Cancel);
            if (final==Cancel || choice==Cancel) { CancelReceive(); return; }
            var files=target.Finish();
            channel.Send(OK,0);
            Finish(batch.Desktop ? "Copia guardada en el escritorio." : "Recibido. Usa Ctrl+V en el Explorador.",files);
        }
    }
    void CancelReceive() {
        channel.Send(Cancel,0);
        Finish("Recepción cancelada.");
    }
}



