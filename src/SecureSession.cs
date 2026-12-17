using System;
using System.IO;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

// One temporary certificate per listening session. The authenticated bootstrap
// carries its SHA-256 pin, so no root certificate is installed on either PC.
sealed class SecureSession : IDisposable {
    X509Certificate2 certificate;
    readonly System.Collections.Generic.List<SslStream> streams=new System.Collections.Generic.List<SslStream>();

    static X509Certificate2 CreateCertificate() {
        using (var rsa=new RSACng(2048)) {
            var request=new CertificateRequest("CN=MatePC",rsa,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1);
            request.CertificateExtensions.Add(new X509KeyUsageExtension(
                X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyEncipherment,true));
            using (var temporary=request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-5),DateTimeOffset.UtcNow.AddDays(1))) {
                // Schannel on .NET Framework needs a Windows key container.
                var encoded=temporary.Export(X509ContentType.Pfx);
                try { return new X509Certificate2(encoded,(string)null,X509KeyStorageFlags.UserKeySet); }
                finally { Array.Clear(encoded,0,encoded.Length); }
            }
        }
    }

    static byte[] Fingerprint(X509Certificate value) {
        using (var sha=SHA256.Create()) return sha.ComputeHash(value.GetRawCertData());
    }

    public Link Open(TcpClient socket, byte[] key, bool host, bool mouse=false, bool audio=false,
                     bool text=false, bool files=false) {
        var wire=socket.GetStream();
        var bootstrap=new Link(wire,key,host,mouse,audio,text,files);
        SslStream tls=null;
        try {
            if (host) {
                if (certificate==null) certificate=CreateCertificate();
                bootstrap.SendBlock(Fingerprint(certificate));
                tls=new SslStream(wire,false);
                tls.AuthenticateAsServer(certificate,false,SslProtocols.Tls12,false);
            } else {
                var expected=bootstrap.ReceiveBlock(32);
                tls=new SslStream(wire,false,delegate(object sender,X509Certificate remote,
                                                     X509Chain chain,SslPolicyErrors errors) {
                    if (remote==null) return false;
                    var actual=Fingerprint(remote);
                    int diff=0;
                    for(int i=0;i<expected.Length;i++) diff |= expected[i]^actual[i];
                    return diff==0;
                });
                string target=BitConverter.ToString(expected,0,16).Replace("-","")+".matepc.local";
                tls.AuthenticateAsClient(target,null,SslProtocols.Tls12,false);
            }
            if (!tls.IsEncrypted || !tls.IsSigned) throw new AuthenticationException("Canal TLS no válido.");
            // Confirm possession of the session key again inside the pinned TLS tunnel.
            var channel=new Link(tls,key,host,mouse,audio,text,files);
            streams.Add(tls);
            return channel;
        } catch {
            if (tls!=null) tls.Dispose();
            throw;
        }
    }

    public void Dispose() {
        foreach (var stream in streams) {
            try { stream.Dispose(); } catch (IOException) {}
        }
        if (certificate!=null) certificate.Dispose();
    }
}

