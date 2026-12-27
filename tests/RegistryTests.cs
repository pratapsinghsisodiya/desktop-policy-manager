using System;
using Microsoft.Win32;
namespace DesktopPolicies {
sealed partial class Manager {
    internal static void RegistryTests(){
        string path=@"Software\DPMTest-"+Guid.NewGuid().ToString("N");
        try{
            using(var test=Registry.CurrentUser.CreateSubKey(path))
            using(Profiles=test.CreateSubKey("Profiles"))
            using(Machine=test.CreateSubKey("Machine")){
                var a=new Account{Sid="Target"};
                string[] names={"NoViewContextMenu","NoDesktop","NoWinKeys","NoTrayContextMenu","NoRun","NoControlPanel","NoFolderOptions","NoThemesTab","NoChangingWallPaper","NoRecentDocsMenu","NoNetConnectDisconnect"};
                using(var target=Profiles.CreateSubKey("Target"))
                using(var other=Profiles.CreateSubKey("Other")){
                    for(int i=0;i<names.Length;i++){
                        string branch=@"Software\Microsoft\Windows\CurrentVersion\Policies\"+(i==8?"ActiveDesktop":"Explorer");
                        using(var key=target.CreateSubKey(branch)){
                            foreach(int initial in new[]{-1,0}){
                                if(initial==0)key.SetValue(names[i],0);
                                Write(a,i,initial,2);
                                if(!object.Equals(key.GetValue(names[i]),1) || Backup(a,i)!=initial || State(other,i)!=-1)
                                    throw new Exception("Apply failed "+names[i]);
                                Write(a,i,1,initial);
                                if(State(target,i)!=initial || Backup(a,i)!=2)throw new Exception("Restore failed "+names[i]);
                            }
                            key.SetValue(names[i],"custom");
                            bool blocked=false;
                            try{Write(a,i,0,2);}catch(InvalidOperationException){blocked=true;}
                            if(!blocked || State(target,i)!=2)throw new Exception("Conflict "+names[i]);
                            key.DeleteValue(names[i]);
                        }
                    }
                    using(var key=target.CreateSubKey(ExplorerPath)){
                        key.SetValue("NoDrives",67108863);
                        if(DriveState(a)!=67108863)throw new Exception("Drive mask");
                    }
                }
            }
        }finally{Registry.CurrentUser.DeleteSubKeyTree(path,false);}
        Console.WriteLine("11 registry rules: apply, restore, isolation, conflict and drive read checks passed.");
    }
}
}
