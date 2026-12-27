using Microsoft.Win32;
using System;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Security.Principal;
namespace DesktopPolicies {
sealed partial class Manager {
    Button taskButton;
    Label taskState;
    const string RunKey=@"Software\Microsoft\Windows\CurrentVersion\Run";
    const string BarName="DesktopPolicyManager.HideTaskbar";
    static string BarCommand {get{return "\""+Application.ExecutablePath+"\" --taskbar";}}
    static string Startup(RegistryKey root){
        using(var k=root.OpenSubKey(RunKey)){
            var v=k==null?null:k.GetValue(BarName,null,RegistryValueOptions.DoNotExpandEnvironmentNames);
            if(v==null)return null;
            var s=v as string;
            if(s==null || !s.EndsWith("\\DesktopPolicyManager.exe\" --taskbar",StringComparison.OrdinalIgnoreCase) && s!=BarCommand)
                throw new InvalidOperationException("Startup entry conflict. Review with IT.");
            return s;
        }
    }
    static bool Configured(Account a){
        using(var root=Profiles.OpenSubKey(a.Sid)){
            if(root==null)throw new InvalidOperationException("Sign the target user in first.");
            return Startup(root)!=null;
        }
    }
    void RefreshBar(Account a){
        taskButton.Enabled=false;taskButton.Text="-";taskState.Text="-";
        if(a==null || a.Sid==admin)return;
        try{
            bool on=Configured(a);
            taskState.Text=on?"Enabled at login":"Disabled";
            taskButton.Text=on?"Disable":"Enable";taskButton.Enabled=true;
        }catch(Exception){taskState.Text="Unavailable";}
    }
    void ToggleBar(){
        var a=users.SelectedItem as Account;
        if(a==null || a.Sid==admin)return;
        try{
            bool on=Configured(a);
            if(taskButton.Text!=(on?"Disable":"Enable"))return;
#if !REGISTRY_TEST
            if(!on && (!Application.ExecutablePath.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles)+"\\",StringComparison.OrdinalIgnoreCase)||BarCommand.Length>259))
                throw new InvalidOperationException("Install in a short folder under Program Files first.");
#endif
            if(!ConfirmAction((on?"Show taskbar and remove the sign-in helper for ":"Hide taskbar at each sign-in using a background helper for ")+a.Name+"?\r\nSave a desktop shortcut first. Sign out and back in after changes. Application access stays unchanged.","Hide taskbar"))return;
            Record(a,-2,on?1:0,"Requested "+taskButton.Text);
            using(var root=Profiles.OpenSubKey(a.Sid,true)){
                if(root==null || (Startup(root)!=null)!=on)throw new InvalidOperationException("Profile changed. Refresh first.");
                using(var key=root.CreateSubKey(RunKey)){
                    if(on)key.DeleteValue(BarName);
                    else key.SetValue(BarName,BarCommand,RegistryValueKind.String);
                }
                if(Startup(root)!=(on?null:BarCommand))throw new InvalidOperationException("Startup change could not be verified.");
            }
            Record(a,-2,on?1:0,"Verified startup "+taskButton.Text);
            message.Text="Startup updated. Sign out and back in to verify the taskbar.";
        }catch(Exception e){MessageBox.Show(this,e.Message,"Hide taskbar");}
        finally{RefreshBar(a);}
    }
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string name,string title);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
    [DllImport("user32.dll")] static extern IntPtr GetShellWindow();
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr h,int mode);
    static void SetBars(bool visible){
        uint shell;
        if(GetWindowThreadProcessId(GetShellWindow(),out shell)==0)return;
        using(var p=Process.GetProcessById((int)shell))
            if(!string.Equals(p.ProcessName,"explorer",StringComparison.OrdinalIgnoreCase))return;
        foreach(var cls in new[]{"Shell_TrayWnd","Shell_SecondaryTrayWnd"}){
            IntPtr h=IntPtr.Zero;
            for(int i=0;i<64;i++){
                h=FindWindowEx(IntPtr.Zero,h,cls,null);
                if(h==IntPtr.Zero)break;
                uint pid;
                if(GetWindowThreadProcessId(h,out pid)!=0 && pid==shell && IsWindowVisible(h)!=visible)
                    ShowWindowAsync(h,visible?4:0);
            }
        }
    }
    static void RunBar(){
        if(Access.Elevated())return;
        bool first;
        using(var mutex=new System.Threading.Mutex(true,@"Local\DesktopPolicyManager.Taskbar",out first)){
            if(!first)return;
            try{
                using(var timer=new Timer{Interval=400}){
                    timer.Tick+=delegate{
                        try{
                            if(Startup(Registry.CurrentUser)!=BarCommand){Application.ExitThread();return;}
                            SetBars(false);
                        }catch(ArgumentException){}catch(InvalidOperationException){Application.ExitThread();}
                        catch(Exception){Application.ExitThread();}
                    };
                    timer.Start();Application.Run();
                }
            }finally{try{SetBars(true);}catch(Exception){}}
        }
    }
}
}