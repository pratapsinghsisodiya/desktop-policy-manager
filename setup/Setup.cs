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
                k.SetValue("Credential",binding,RegistryValueKind.Binary);k.Flush();
            }
            if(!Installation.Load(Registry.LocalMachine,Installation.PathToApp,Installation.PathToApp))throw new IOException("Registration verification failed.");
            using(var test=Access.Unlock(user,password))if(test==null)throw new IOException("Login verification failed.");
        }catch{
            if(registered)Registry.LocalMachine.DeleteSubKeyTree(Installation.Root,false);
            File.Delete(book);File.Delete(Installation.PathToApp);Directory.Delete(Installation.Folder);throw;
        }
    }
    [STAThread] static void Main(){
        Application.EnableVisualStyles();
        try{
            if(Access.PackagePart(1)==null || Access.PackagePart(2)==null)throw new InvalidOperationException("Incomplete setup. Obtain the packaged build from IT.");
            if(!Access.Elevated())throw new InvalidOperationException("IT administrator approval required.");
            bool first;
            using(var guard=new System.Threading.Mutex(true,@"Global\DesktopPolicyManager_v1",out first)){
                if(!first)throw new InvalidOperationException("Close the other manager or setup first.");
                CheckTarget();
                using(var dialog=Welcome()){
                    if(dialog.ShowDialog()==DialogResult.OK)
                        MessageBox.Show("Installed and login verified. Keep setup with IT. Open the manager normally from:\r\n"+Installation.PathToApp,"Desktop Policy Manager 1.6.0");
                }
            }
        }catch(Exception e){MessageBox.Show(e.Message,"Setup stopped");}
    }
}
}