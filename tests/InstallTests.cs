using System;
using System.IO;
using Microsoft.Win32;
using DesktopPolicies;
class InstallTests {
    internal static void Run(){
        if(!String.IsNullOrEmpty(Environment.GetEnvironmentVariable("GITHUB_WORKSPACE")))
            Directory.SetCurrentDirectory(Environment.GetEnvironmentVariable("GITHUB_WORKSPACE"));
        string path=@"Software\DpmSetupTest"+Guid.NewGuid().ToString("N");
        string tmp=Path.GetTempFileName(),pass=Guid.NewGuid().ToString("N");
        try{
            using(var root=Registry.CurrentUser.CreateSubKey(path)){
                byte[] raw=Access.Challenge(),exe=Installation.Package(raw,null,null);
                File.WriteAllBytes(tmp,exe);
                if(Environment.GetEnvironmentVariable("DPM_FOREIGN")=="1"){
                    using(var k=root.CreateSubKey(Installation.Root))
                        k.SetValue("Credential",File.ReadAllBytes("sample.dpapi"));
                    File.WriteAllBytes(tmp,File.ReadAllBytes("sample.bin"));
                    if(Installation.Load(root,tmp,tmp))throw new Exception("Copied machine data accepted");
                    Console.WriteLine("Cross-machine copy rejected on second Windows runner.");
                    return;
                }
                if(Installation.Load(root,tmp,tmp))throw new Exception("Unregistered copy accepted");
                using(var k=root.CreateSubKey(Installation.Root))
                    k.SetValue("Credential",Installation.Protect("OperatorTest",pass,exe));
                if(Environment.GetEnvironmentVariable("CI")=="true"){
                    File.WriteAllBytes("sample.bin",exe);
                    using(var k=root.OpenSubKey(Installation.Root))
                        File.WriteAllBytes("sample.dpapi",(byte[])k.GetValue("Credential"));
                }
                if(Installation.Load(root,tmp,tmp+".other")||!Installation.Load(root,tmp,tmp))throw new Exception("Location check failed");
                using(var cert=Access.Unlock("OperatorTest",pass))
                    if(cert==null || Access.Unlock("Other",pass)!=null || Access.Unlock("OperatorTest","bad password")!=null)
                        throw new Exception("Login check failed");
                File.WriteAllBytes(tmp,Installation.Package(raw,null,null));
                if(Installation.Load(root,tmp,tmp))throw new Exception("Another installation accepted");
                File.WriteAllBytes(tmp,exe);
                if(!Installation.Load(root,tmp,tmp))throw new Exception("Reopen failed");
                Console.WriteLine("Installation checks passed: absent binding, alternate path, valid and invalid login, foreign installation, reopen.");
            }
        }finally{File.Delete(tmp);Registry.CurrentUser.DeleteSubKeyTree(path,false);}
    }
}