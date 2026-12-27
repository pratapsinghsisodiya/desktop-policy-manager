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
    const string PublicModulus="vcteOtsHIeGbPA+5bjKTixxCQ9b9WUxrr+rFf9QWu3kDioKmGYN3ThmVXsqlv4BHNl/ORmZYDa/cyuLd5R8nlTwWQOF3x51SmAq/or4eOf6VMzpuidMDakMrFYgNEJmbJvR+pAG/RIaJJg4+KTA0SpTWOjiPNlG1U1Yfh+UbFylGVuvFWABmxubXoJ+FwmKPwNBlv3lK9zJhXKYX8HkAPO+GR0Pd4ZENhoyMI7bC55gNvstLK0Xhy1OmVyft1VSnAadH7JOf7N7YcGSvwmI9kmaYFbNeRClHFiWprp/1ljwN734RpQN/+aRf4KUyopK/QbIFYwjImcixr63Av+FSsw==";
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
        var data=File.ReadAllBytes(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Access.dat"));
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