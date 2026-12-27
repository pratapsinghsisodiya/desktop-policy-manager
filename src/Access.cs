using System;
using System.IO;
using System.IO.Pipes;
using System.Diagnostics;
using System.Security.Principal;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Windows.Forms;
using System.Threading.Tasks;
namespace DesktopPolicies {
internal static class Access {
    const string PublicModulus="2ghFqrp3+KW6nwhUUczz+ISnySr+bd6uNhsxUsf1PTjw0ItR4Qu7NxDr3YuC5qbpsVncILaVJO3ONhqNsgu7J5c461V4h8LbD7iHPgl+WXNpi3b3CSEi0rrguSHbelzcG6grBnwHRmFtlI9sjGX9lTstywKkFdCaopF5ftXIK4Y82qDidb2soaBV2SzHVJ3w2sC3VZNI+ZZ9To7L2lDPFov8c0KjMNKExJa9WDTfqumvQauRE7vN4v9vZv2xCgdNVIiy2zojxhaAD1HmyV/n7wrZKOo4G9dKc3tmoPX6jIAL5heB7xG0h5nWP8u7TTV7C9Rs6hY9y7Vxc3SwdetnXQ==";
    // Private distribution adds three length-prefixed parts, followed by their total length and DPM5.
    internal static byte[] PackagePart(int index){
        using(var stream=File.OpenRead(Application.ExecutablePath))
        using(var reader=new BinaryReader(stream)){
            stream.Seek(-8,SeekOrigin.End);
            int size=reader.ReadInt32();
            if(reader.ReadInt32()!=0x354D5044 || size<12 || size>1200000 || size>stream.Length-8)return null;
            stream.Seek(-8-size,SeekOrigin.End);
            for(int i=0;i<3;i++){
                int n=reader.ReadInt32();
                if(n<0 || n>524288 || n>stream.Length-8-stream.Position)throw new InvalidDataException("Invalid package.");
                if(i==index)return n==0?null:reader.ReadBytes(n);
                stream.Position+=n;
            }
            return null;
        }
    }
    internal static bool Elevated(){
        using(var id=WindowsIdentity.GetCurrent())return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);
    }
    internal static byte[] Challenge(){
        var bytes=new byte[32];using(var rng=RandomNumberGenerator.Create())rng.GetBytes(bytes);return bytes;
    }
    internal static bool Verify(byte[] challenge,byte[] signature){return VerifyWith(PublicModulus,challenge,signature);}
    internal static bool VerifyWith(string modulus,byte[] challenge,byte[] signature){
        using(var key=new RSACng()){
            key.ImportParameters(new RSAParameters{Modulus=Convert.FromBase64String(modulus),Exponent=new byte[]{1,0,1}});
            return key.VerifyData(challenge,signature,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1);
        }
    }
    internal static byte[] Sign(X509Certificate2 cert,byte[] challenge){
        using(var key=cert.GetRSAPrivateKey())return key.SignData(challenge,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1);
    }
    internal static X509Certificate2 Unlock(string user,string password){
        if(string.IsNullOrWhiteSpace(user)||string.IsNullOrEmpty(password)||user.Contains("|")||password.Contains("|")||password.Contains("\0"))return null;
        var data=PackagePart(0);
        if(data==null)return null;
        if(data.Length>16384)throw new InvalidDataException("Invalid application access file.");
        X509Certificate2 cert=null;
        try{
            cert=new X509Certificate2(data,user+"|"+password,X509KeyStorageFlags.EphemeralKeySet);
            byte[] test=Challenge();
            if(Verify(test,Sign(cert,test)))return cert;
        }catch(CryptographicException){}
        if(cert!=null)cert.Dispose();return null;
    }
    static byte[] Read(Stream pipe,int size){
        var memory=new byte[size];
        for(int pos=0;pos<size;){
            int count=pipe.Read(memory,pos,size-pos);
            if(count<=0)throw new EndOfStreamException();
            pos+=count;
        }
        return memory;
    }
    internal static bool Accept(string id){
        Guid guid;
        if(!Elevated()||!Guid.TryParseExact(id,"N",out guid))return false;
        using(var pipe=new NamedPipeClientStream(".","DPM-"+guid.ToString("N"),PipeDirection.InOut,PipeOptions.None,TokenImpersonationLevel.Anonymous)){
            pipe.Connect(5000);
            var check=Task.Run(()=>{
                var nonce=Challenge();pipe.Write(nonce,0,nonce.Length);
                return Verify(nonce,Read(pipe,256));
            });
            return check.Wait(10000)&&check.Result;
        }
    }
    [System.Runtime.InteropServices.DllImport("kernel32.dll")]
    static extern bool GetNamedPipeClientProcessId(Microsoft.Win32.SafeHandles.SafePipeHandle pipe,out uint pid);
    internal static void Elevate(X509Certificate2 cert){
        string id=Guid.NewGuid().ToString("N");
        var security=new PipeSecurity();
        security.AddAccessRule(new PipeAccessRule(WindowsIdentity.GetCurrent().User,PipeAccessRights.FullControl,AccessControlType.Allow));
        security.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid,null),PipeAccessRights.ReadWrite,AccessControlType.Allow));
        using(var pipe=new NamedPipeServerStream("DPM-"+id,PipeDirection.InOut,1,PipeTransmissionMode.Byte,PipeOptions.Asynchronous,4096,4096,security)){
            var wait=pipe.WaitForConnectionAsync();
            using(var child=Process.Start(new ProcessStartInfo(Application.ExecutablePath,"--handoff "+id){UseShellExecute=true,Verb="runas",WorkingDirectory=AppDomain.CurrentDomain.BaseDirectory})){
                uint pid;
                if(!wait.Wait(12000)||!GetNamedPipeClientProcessId(pipe.SafePipeHandle,out pid)||pid!=child.Id)
                    throw new InvalidOperationException("Administrator handoff failed. Close and try again.");
                var nonce=Read(pipe,32);
                byte[] sig=Sign(cert,nonce);
                pipe.Write(sig,0,sig.Length);
                pipe.WaitForPipeDrain();
            }
        }
    }
}
}