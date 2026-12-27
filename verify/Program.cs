using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

class PolicyCheck {
    [DllImport("shell32.dll",ExactSpelling=true)] static extern uint SHRestricted(uint rule);
    [StructLayout(LayoutKind.Sequential)] struct Bar {
        public uint size;
        public IntPtr window;
        public uint callback,edge;
        public int left,top,right,bottom;
        public IntPtr state;
    }
    [DllImport("shell32.dll")] static extern UIntPtr SHAppBarMessage(uint message,ref Bar data);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr FindWindow(string name,string title);
    static readonly string[] names={"NoViewContextMenu","NoDesktop","NoWinKeys","NoTrayContextMenu","NoRun","NoControlPanel","NoFolderOptions","NoThemesTab","NoChangingWallPaper","NoRecentDocsMenu","NoNetConnectDisconnect","NoDrives"};
    // Windows SDK RESTRICTIONS, in the same order as names.
    static readonly uint[] ids={0x4000000,0x40,0x40000044,0x2000000,1,0x40000027,0x40000021,0x4000005C,0x40000011,0x40000003,0x8000000,0x100};
    static string Read(RegistryKey root,string name){
        try{
            using(var k=root.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Policies\"+(name=="NoChangingWallPaper"?"ActiveDesktop":"Explorer"))){
                object v=k==null?null:k.GetValue(name,null,RegistryValueOptions.DoNotExpandEnvironmentNames);
                return v==null?"-":v is int && k.GetValueKind(name)==RegistryValueKind.DWord?unchecked((uint)(int)v).ToString():"custom";
            }
        }catch(Exception){return "unreadable";}
    }
    static string Snapshot(){
        var b=new StringBuilder("Desktop Policy Check | Current account | 13 observations\r\n");
        using(var os=Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
            b.AppendLine(os.GetValue("EditionID")+" "+os.GetValue("DisplayVersion")+" build "+os.GetValue("CurrentBuildNumber")+"."+os.GetValue("UBR"));
        b.AppendLine("User and machine registry values: - absent, 0 off, 1 set. Drives use a bit mask.");
        b.AppendLine("Shell is SHRestricted in this process. Confirm the visible effect separately.");
        b.AppendLine("Rule                          User        Machine     Shell");
        for(int i=0;i<names.Length;i++){
            string shell;
            try{shell=SHRestricted(ids[i]).ToString();}catch(Exception){shell="unavailable";}
            b.AppendLine(names[i].PadRight(30)+Read(Registry.CurrentUser,names[i]).PadRight(12)+Read(Registry.LocalMachine,names[i]).PadRight(12)+shell);
        }
        var bar=new Bar{window=FindWindow("Shell_TrayWnd",null),size=(uint)Marshal.SizeOf(typeof(Bar))};
        b.AppendLine("Taskbar auto-hide: "+(bar.window==IntPtr.Zero?"no interactive taskbar":(SHAppBarMessage(4,ref bar).ToUInt64()&1)!=0?"on":"off"));
        b.AppendLine("NoRecentDocsMenu targets a legacy menu. Modern Start can differ.");
        return b.ToString();
    }
    [STAThread] static int Main(string[] args){
        if(args.Length==1 && args[0]=="--check"){
            var s=Snapshot();
            return names.Length==12 && ids.Length==12 && s.Contains("Taskbar auto-hide:") && !s.Contains("unavailable")?0:1;
        }
        Application.EnableVisualStyles();
        if(new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator)){
            MessageBox.Show("Open normally from the affected standard account. Do not run as administrator.");return 2;
        }
        using(var f=new Form{Text="Desktop Policy Check | Read only | Ctrl+A then Ctrl+C to copy",ClientSize=new Size(800,460),StartPosition=FormStartPosition.CenterScreen}){
            string result=Snapshot();
            var save=new Button{Text="Save report as text",Dock=DockStyle.Bottom,Height=52};
            save.Click+=delegate{
                using(var d=new SaveFileDialog{FileName="PolicyCheck-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".txt",Filter="Text|*.txt"}){
                    if(d.ShowDialog(f)==DialogResult.OK){
                        try{System.IO.File.WriteAllText(d.FileName,result);}
                        catch(Exception ex){MessageBox.Show(f,ex.Message);}
                    }
                }
            };
            f.Controls.Add(new TextBox{Text=result,ReadOnly=true,Multiline=true,WordWrap=false,ScrollBars=ScrollBars.Both,Dock=DockStyle.Fill,Font=new Font(FontFamily.GenericMonospace,10)});
            f.Controls.Add(save);
            Application.Run(f);
        }
        return 0;
    }
}