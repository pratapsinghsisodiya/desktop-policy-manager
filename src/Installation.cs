using System;
using System.IO;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Microsoft.Win32;
using System.Windows.Forms;
namespace DesktopPolicies {
internal static class Installation {
    internal const string Root=@"SOFTWARE\OpenDesktopPolicyManager\Install16";
    internal static string Folder {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"Desktop Policy Manager");}}
    internal static string PathToApp {get{return Path.Combine(Folder,"DesktopPolicyManager.exe");}}
    internal static string KeyPassword(string name,string password,string modulus){
        using(var k=new Rfc2898DeriveBytes(name+"|"+password,Convert.FromBase64String(modulus),600000,HashAlgorithmName.SHA256))
            return Convert.ToBase64String(k.GetBytes(32));
    }
    internal static bool Load(RegistryKey root,string exe,string expected){
        Access.Bind("Unconfigured",null,null);
        if(!String.Equals(exe,expected,StringComparison.OrdinalIgnoreCase))return false;
        using(var entry=root.OpenSubKey(Root)){
            if(entry==null)return false;
            var blob=entry.GetValue("Credential") as byte[];
            if(blob==null)return false;
            try{
                byte[] fileHash;
                using(var stream=File.OpenRead(exe))
                using(var sha=SHA256.Create())fileHash=sha.ComputeHash(stream);
                var clear=ProtectedData.Unprotect(blob,fileHash,DataProtectionScope.LocalMachine);
                try{
                    using(var reader=new BinaryReader(new MemoryStream(clear))){
                        var name=reader.ReadString();var modulus=reader.ReadString();
                        var key=reader.ReadBytes(16385);
                        if(key.Length==0 || key.Length>16384 || name.Length==0 || Convert.FromBase64String(modulus).Length!=256)return false;
                        Access.Bind(name,modulus,key);return true;
                    }
                }finally{Array.Clear(clear,0,clear.Length);}
            }catch(CryptographicException){return false;}
        }
    }

    internal static byte[] Migrate(byte[] existing,byte[] original,byte[] replacement){
        using(var h=SHA256.Create()){
            var data=ProtectedData.Unprotect(existing,h.ComputeHash(original),DataProtectionScope.LocalMachine);
            try{return ProtectedData.Protect(data,h.ComputeHash(replacement),DataProtectionScope.LocalMachine);}
            finally{Array.Clear(data,0,data.Length);}
        }
    }
    internal static bool Authorized(bool elevated,string enrolled,string current,string verified){
        return elevated && !String.IsNullOrEmpty(enrolled) && enrolled==current && current==verified;
    }
    internal static void ReplacePassword(RegistryKey root,string exe,string password,string verified){
        using(var id=System.Security.Principal.WindowsIdentity.GetCurrent())
        using(var k=root.OpenSubKey(Root,true)){
            var expected=k.GetValue("RecoverySid") as string;
#if REGISTRY_TEST
            bool elevated=true;
#else
            bool elevated=Access.Elevated();
#endif
            if(!Authorized(elevated,expected,id.User.Value,verified))throw new UnauthorizedAccessException("IT account required.");
            if(!Load(root,exe,exe))throw new InvalidOperationException("Registration unavailable.");
            var name=Access.LoginName;
            using(var old=Access.Unlock(name,password))if(old!=null)throw new ArgumentException("Choose a different password.");
            var previous=(byte[])k.GetValue("Credential");
            var next=Protect(name,password,File.ReadAllBytes(exe));
            try{
                k.SetValue("Credential",next,RegistryValueKind.Binary);k.Flush();
                if(!Load(root,exe,exe))throw new IOException("Registration check failed.");
                using(var check=Access.Unlock(name,password))if(check==null)throw new IOException("Verification failed.");
            }catch{
                k.SetValue("Credential",previous,RegistryValueKind.Binary);k.Flush();Load(root,exe,exe);throw;
            }
        }
    }
    internal static byte[] Protect(string name,string password,byte[] exe){
        if(String.IsNullOrWhiteSpace(name)||name.Trim()!=name||name.Contains("|")||name.Length>64||
           String.IsNullOrWhiteSpace(password)||password.Length<12||password.Length>128||password.Contains("|"))
            throw new ArgumentException("Choose a user ID and a password of at least 12 characters. Avoid | and outer spaces in the ID.");
        using(var rsa=new RSACng(2048)){
            string modulus=Convert.ToBase64String(rsa.ExportParameters(false).Modulus);
            var req=new CertificateRequest("CN=Desktop Policy Manager application login",rsa,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1);
            using(var cert=req.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1),DateTimeOffset.UtcNow.AddYears(10)))
            using(var output=new MemoryStream())
            using(var writer=new BinaryWriter(output))
            using(var sha=SHA256.Create()){
                var pw=KeyPassword(name,password,modulus);
                byte[] key=cert.Export(X509ContentType.Pfx,pw);
                using(var check=new X509Certificate2(key,pw,X509KeyStorageFlags.EphemeralKeySet)){
                    var nonce=Access.Challenge();
                    if(!Access.VerifyWith(modulus,nonce,Access.Sign(check,nonce)))throw new CryptographicException();
                }
                writer.Write(name);writer.Write(modulus);writer.Write(key);writer.Flush();
                return ProtectedData.Protect(output.ToArray(),sha.ComputeHash(exe),DataProtectionScope.LocalMachine);
            }
        }
    }
    internal static byte[] Package(byte[] program,byte[] provider,byte[] customer){
        using(var output=new MemoryStream())
        using(var w=new BinaryWriter(output)){
            w.Write(program);
            foreach(var part in new[]{Access.Challenge(),provider??new byte[0],customer??new byte[0]}){
                w.Write(part.Length);w.Write(part);
            }
            w.Write((int)output.Position-program.Length);w.Write(0x354D5044);w.Flush();return output.ToArray();
        }
    }

}
}