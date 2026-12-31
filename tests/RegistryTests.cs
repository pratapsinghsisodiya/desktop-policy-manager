using System;
using Microsoft.Win32;
namespace DesktopPolicies {
sealed partial class Manager {
    static void Capture(System.Windows.Forms.Form d,string filename){
        d.ShowInTaskbar=false;d.Opacity=0;d.Show();d.Refresh();
        using(var image=new System.Drawing.Bitmap(d.Width,d.Height)){
            d.DrawToBitmap(image,d.ClientRectangle.Size==d.Size?d.ClientRectangle:new System.Drawing.Rectangle(0,0,d.Width,d.Height));
            var offset=d.PointToScreen(System.Drawing.Point.Empty);
            using(var inner=image.Clone(new System.Drawing.Rectangle(offset.X-d.Left,offset.Y-d.Top,d.ClientSize.Width,d.ClientSize.Height),image.PixelFormat))
                inner.Save(filename,System.Drawing.Imaging.ImageFormat.Png);
        }
        d.Close();
    }
    internal static void RegistryTests(){
        System.Windows.Forms.Application.EnableVisualStyles();
        string path=@"Software\DPMTest-"+Guid.NewGuid().ToString("N");
        try{
            using(var test=Registry.CurrentUser.CreateSubKey(path))
            using(Profiles=test.CreateSubKey("Profiles"))
            using(Machine=test.CreateSubKey("Machine")){
                var a=new Account{Sid="Target"};
                string[] names={"NoViewContextMenu","NoDesktop","NoWinKeys","NoTrayContextMenu","NoRun","NoControlPanel","NoFolderOptions","NoThemesTab","NoChangingWallPaper","NoRecentDocsMenu","NoNetConnectDisconnect","DisableControlCenter","AllowEdgeSwipe"};
                using(var target=Profiles.CreateSubKey("Target"))
                using(var other=Profiles.CreateSubKey("Other")){
                    using(var d=Welcome())Capture(d,"SignIn.png");
                    using(var d=new Manager()){
                        a.Name=@"TEST-PC\Operator";
                        d.users.Items.Add(a);d.users.SelectedIndex=0;
                        if(d.actions.Length!=13 || !d.actions[0].Enabled)throw new Exception("Form initialization failed");
                        Capture(d,"Manager.png");
                        ButtonTests(a,target,other);
                        RecoveryTests(a,target);
                    }
                    for(int i=0;i<names.Length;i++){
                        string branch=i==12?@"Software\Policies\Microsoft\Windows\EdgeUI":i==11?@"Software\Policies\Microsoft\Windows\Explorer":@"Software\Microsoft\Windows\CurrentVersion\Policies\"+(i==8?"ActiveDesktop":"Explorer");
                        using(var key=target.CreateSubKey(branch)){
                            foreach(int initial in new[]{-1,0}){
                                if(initial==0)key.SetValue(names[i],i==12?1:0);
                                Write(a,i,initial,2);
                                if(!object.Equals(key.GetValue(names[i]),i==12?0:1) || Backup(a,i)!=initial || State(other,i)!=-1)
                                    throw new Exception("Apply failed "+names[i]);
                                Write(a,i,1,initial);
                                if(i==12 && (!object.Equals(key.GetValue(names[i]),initial<0?null:(object)1) || Machine.OpenSubKey(branch)!=null || other.OpenSubKey(branch)!=null))throw new Exception("Edge policy restoration/isolation failed");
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
        Console.WriteLine("13 registry rules: apply, restore, isolation, conflict and drive read checks passed.");
    }
}
}
