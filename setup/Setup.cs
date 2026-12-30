using System;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using Microsoft.Win32;
namespace DesktopPolicies {
sealed partial class Manager {
    static void CheckTarget(){
        using(var key=Registry.LocalMachine.OpenSubKey(Installation.Root))
            if(key!=null)throw new InvalidOperationException("An installation is already registered. Existing credentials will not be reset.");
        if(Directory.Exists(Installation.Folder))throw new IOException("The destination folder already exists. Close the old version and ask IT to back it up and move it before setup.");
    }
    static void Create(string path,byte[] bytes){
        using(var file=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))file.Write(bytes,0,bytes.Length);
    }
    static void Install(string user,string password){
        CheckTarget();
        byte[] app;
        using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("ManagerBinary"))
        using(var r=new BinaryReader(s))
            app=Installation.Package(r.ReadBytes((int)s.Length),Access.PackagePart(1),Access.PackagePart(2));
        var binding=Installation.Protect(user,password,app);
        CheckTarget();
        string book=Path.Combine(Installation.Folder,"Audit.xlsx");
        Directory.CreateDirectory(Installation.Folder);
        bool registered=false;
        try{
            Create(Installation.PathToApp,app);
            Create(book,Convert.FromBase64String(WorkbookTemplate.Blank));
            using(var k=Registry.LocalMachine.CreateSubKey(Installation.Root)){
                registered=true;
                k.SetValue("RecoverySid",System.Security.Principal.WindowsIdentity.GetCurrent().User.Value);
                k.SetValue("Credential",binding,RegistryValueKind.Binary);k.Flush();
            }
            if(!Installation.Load(Registry.LocalMachine,Installation.PathToApp,Installation.PathToApp))throw new IOException("Registration verification failed.");
            using(var test=Access.Unlock(user,password))if(test==null)throw new IOException("Login verification failed.");
        }catch{
            if(registered)Registry.LocalMachine.DeleteSubKeyTree(Installation.Root,false);
            File.Delete(book);File.Delete(Installation.PathToApp);Directory.Delete(Installation.Folder);throw;
        }
    }
    static void Upgrade(RegistryKey k,string sid){
        var previous=k.GetValue("RecoverySid") as string;
        if(previous!=null && previous!=sid)throw new UnauthorizedAccessException("Use the IT administrator registered during installation to upgrade.");
        string path=Installation.PathToApp;
        if(!Installation.Load(Registry.LocalMachine,path,path))throw new InvalidOperationException("Existing installation could not be verified.");
        if(System.Diagnostics.FileVersionInfo.GetVersionInfo(path).FileVersion=="1.7.1.0")throw new InvalidOperationException("Version 1.7.1 already installed.");
        if(MessageBox.Show("Upgrade the existing installation in place? Your application login, policy settings and audit records will stay unchanged.","Upgrade to 1.7.1",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
        byte[] app;
        using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("ManagerBinary"))
        using(var r=new BinaryReader(s))
            app=Installation.Package(r.ReadBytes((int)s.Length),Access.PackagePart(1),Access.PackagePart(2));
        var old=(byte[])k.GetValue("Credential");
        var next=Installation.Migrate(old,File.ReadAllBytes(path),app);
        string tmp=path+"."+Guid.NewGuid().ToString("N"),backup=tmp+".bak";
        Create(tmp,app);
        try{
            File.Replace(tmp,path,backup);
            try{
                k.SetValue("Credential",next,RegistryValueKind.Binary);k.SetValue("RecoverySid",sid);k.Flush();
                if(!Installation.Load(Registry.LocalMachine,path,path))throw new IOException("Upgrade verification failed.");
            }catch{
                File.Replace(backup,path,null);k.SetValue("Credential",old,RegistryValueKind.Binary);
                if(previous==null)k.DeleteValue("RecoverySid",false);else k.SetValue("RecoverySid",previous);k.Flush();throw;
            }
            File.Delete(backup);
            MessageBox.Show("Upgrade complete. Open the installed app normally.");
        }finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
    [STAThread] static void Main(){
        Application.EnableVisualStyles();
        try{
            if(Access.PackagePart(1)==null || Access.PackagePart(2)==null)throw new InvalidOperationException("Incomplete setup. Obtain the packaged build from IT.");
            if(!Access.Elevated())throw new InvalidOperationException("IT administrator approval required.");
            bool first;
            using(var guard=new System.Threading.Mutex(true,@"Global\DesktopPolicyManager_v1",out first)){
                if(!first)throw new InvalidOperationException("Close the other manager or setup first.");
                using(var actor=System.Security.Principal.WindowsIdentity.GetCurrent()){
                    if(actor.IsSystem)throw new InvalidOperationException("Use a named Windows administrator account.");
                    if(MessageBox.Show("Use "+actor.Name+" as the only IT administrator for password recovery? Choose No to cancel.","Confirm recovery account",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
                    using(var registration=Registry.LocalMachine.OpenSubKey(Installation.Root,true))
                        if(registration!=null){Upgrade(registration,actor.User.Value);return;}
                }
                CheckTarget();
                using(var dialog=Welcome()){
                    if(dialog.ShowDialog()==DialogResult.OK)
                        MessageBox.Show("Installed and login verified. Keep setup with IT. Open the manager normally from:\r\n"+Installation.PathToApp,"Desktop Policy Manager 1.7.1");
                }
            }
        }catch(Exception e){MessageBox.Show(e.Message,"Setup stopped");}
    }
}
}