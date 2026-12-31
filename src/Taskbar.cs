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
            taskState.Text=on?HelperStatus(a):"Enabled";
            taskButton.Text=on?"Enable":"Disable";taskButton.Enabled=true;
        }catch(Exception){taskState.Text="Unavailable";}
    }
    bool barChanging;
    void ToggleBar(){
        var a=users.SelectedItem as Account;
        if(a==null || a.Sid==admin)return;
        try{
            bool on=Configured(a);
            if(taskButton.Text!=(on?"Enable":"Disable"))return;
#if !REGISTRY_TEST
            if(!on && (!Application.ExecutablePath.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles)+"\\",StringComparison.OrdinalIgnoreCase)||BarCommand.Length>259))
                throw new InvalidOperationException("Install in a short folder under Program Files first.");
#endif
            if(!ConfirmAction((on?"Show the taskbar and remove the sign-in helper for ":"Hide the taskbar now and at future sign-ins for ")+a.Name+"?\r\nOnly the selected user is targeted. Keep a shortcut to this manager.","Windows taskbar"))return;
            barChanging=true;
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
#if !REGISTRY_TEST
            if(!on){
                message.Text="Starting the taskbar helper for "+a.Name+"...";message.Refresh();
                StartOperatorHelper(a);
                message.Text="Check the live status for "+a.Name+". Hidden means Windows reports a masked taskbar.";
            }else message.Text="Taskbar hiding removed for "+a.Name+". If it stays hidden, sign out and back in.";
#endif
        }catch(Exception e){MessageBox.Show(this,e.Message,"Windows taskbar");}
        finally{barChanging=false;RefreshBar(a);}
    }
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string name,string title);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
    [DllImport("user32.dll")] static extern IntPtr GetShellWindow();
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr h,int mode);
    static bool SetBars(bool visible){
        bool found=false,ok=true;
        uint shell;
        if(GetWindowThreadProcessId(GetShellWindow(),out shell)==0)return false;
        using(var p=Process.GetProcessById((int)shell))
            if(!string.Equals(p.ProcessName,"explorer",StringComparison.OrdinalIgnoreCase))return false;
        foreach(var cls in new[]{"Shell_TrayWnd","Shell_SecondaryTrayWnd"}){
            IntPtr h=IntPtr.Zero;
            for(int i=0;i<64;i++){
                h=FindWindowEx(IntPtr.Zero,h,cls,null);
                if(h==IntPtr.Zero)break;
                uint pid;
                if(GetWindowThreadProcessId(h,out pid)==0 || pid!=shell)continue;
                found=true;
                if(!SetDrawingArea(h,visible))ok=false;
                if(IsWindowVisible(h)!=visible)ShowWindowAsync(h,visible?4:0);
            }
        }
        return found && ok;
    }
    const string LiveKey=@"Software\OpenDesktopPolicyManager\TaskbarSession";
    static string HelperStatus(Account a){
#if REGISTRY_TEST
        return "Enabled at login";
#else
        try{
            using(var k=Profiles.OpenSubKey(a.Sid+"\\"+LiveKey)){
                if(k!=null && k.GetValue("Pid") is int){
                    using(var p=Process.GetProcessById((int)k.GetValue("Pid"))){
                        if(String.Equals(p.ProcessName,"DesktopPolicyManager",StringComparison.OrdinalIgnoreCase) && p.StartTime.ToUniversalTime().Ticks==(long)k.GetValue("Start"))
                            return (string)k.GetValue("State","Starting");
                    }
                }
            }
        }catch(Exception){}
        return "Not running";
#endif
    }
    internal static string BarStatus(bool found,bool masked,bool visible){
        if(!found)return "Waiting for bar";
        if(masked)return "Hidden (mask)";
        return visible?"Still visible":"Fallback only";
    }
    static void EnsureHelper(){
        try{
            if(Access.Elevated() || Startup(Registry.CurrentUser)!=BarCommand)return;
            System.Threading.Mutex running;
            if(System.Threading.Mutex.TryOpenExisting(@"Local\DesktopPolicyManager.Taskbar",out running)){running.Dispose();return;}
            using(var p=Process.Start(new ProcessStartInfo(Application.ExecutablePath,"--taskbar"){UseShellExecute=false})){}
        }catch(Exception){}
    }
    delegate void EventCallback(IntPtr hook,uint kind,IntPtr hwnd,int obj,int child,uint thread,uint time);
    [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint min,uint max,IntPtr module,EventCallback callback,uint pid,uint thread,uint flags);
    [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr hook);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,System.Text.StringBuilder name,int length);
    sealed class BarMonitor:IDisposable {
        readonly EventCallback callback;
        uint owner;
        IntPtr show,uncloak;
        internal bool Listening {get{return show!=IntPtr.Zero;}}
#if REGISTRY_TEST
        internal IntPtr TestWindow;
        internal int Hits;
#endif
        internal BarMonitor(){callback=OnWindow;}
        internal void Watch(uint pid){
            if(pid==owner && Listening)return;
            Dispose();owner=pid;
            if(pid==0)return;
            show=SetWinEventHook(0x8002,0x8002,IntPtr.Zero,callback,pid,0,0);
            uncloak=SetWinEventHook(0x8018,0x8018,IntPtr.Zero,callback,pid,0,0);
        }
        void OnWindow(IntPtr hook,uint kind,IntPtr h,int obj,int child,uint thread,uint time){
            try{
                if(h==IntPtr.Zero || obj!=0 || child!=0 || owner==0 || !IsWindowVisible(h))return;
                uint pid;
                if(GetWindowThreadProcessId(h,out pid)==0 || pid!=owner)return;
#if REGISTRY_TEST
                if(h!=TestWindow)return;
                Hits++;
#else
                var cls=new System.Text.StringBuilder(128);
                GetClassName(h,cls,128);
                if(cls.ToString()!="Shell_TrayWnd" && cls.ToString()!="Shell_SecondaryTrayWnd")return;
                uint current;
                if(GetWindowThreadProcessId(GetShellWindow(),out current)==0 || current!=owner)return;
#endif
                ShowWindowAsync(h,0);
            }catch(Exception){}
        }
        public void Dispose(){
            owner=0;
            if(show!=IntPtr.Zero)UnhookWinEvent(show);
            if(uncloak!=IntPtr.Zero)UnhookWinEvent(uncloak);
            show=uncloak=IntPtr.Zero;
        }
    }
    static void RunBar(){
        if(Access.Elevated())return;
        bool first;
        using(var mutex=new System.Threading.Mutex(true,@"Local\DesktopPolicyManager.Taskbar",out first)){
            if(!first)return;
            if(Startup(Registry.CurrentUser)!=BarCommand)return;
            var app=new ApplicationContext();
            using(var listener=new BarMonitor())
            using(var timer=new Timer{Interval=80}){
                RegistryKey live=null;string state=null;
                try{
                    try{
                        live=Registry.CurrentUser.CreateSubKey(LiveKey,RegistryKeyPermissionCheck.ReadWriteSubTree,RegistryOptions.Volatile);
                        using(var me=Process.GetCurrentProcess()){
                            live.SetValue("Pid",me.Id);
                            live.SetValue("Start",me.StartTime.ToUniversalTime().Ticks,RegistryValueKind.QWord);
                        }
                    }catch(Exception){}
                    int turns=0;uint shell=0;bool clipped=false;
                    Action check=delegate{
                        if(turns++%5==0){
                            try{if(Startup(Registry.CurrentUser)!=BarCommand){app.ExitThread();return;}}
                            catch(Exception){app.ExitThread();return;}
                        }
                        try{
                            uint pid;
                            GetWindowThreadProcessId(GetShellWindow(),out pid);
                            if(pid!=shell || (!listener.Listening && turns%60==1)){
                                shell=pid;listener.Watch(0);
                                if(pid!=0)using(var p=Process.GetProcessById((int)pid)){
                                    if(String.Equals(p.ProcessName,"explorer",StringComparison.OrdinalIgnoreCase))listener.Watch(pid);
                                }
                            }
                            IntPtr primary=FindWindowEx(IntPtr.Zero,IntPtr.Zero,"Shell_TrayWnd",null);
                            if(primary!=IntPtr.Zero && IsWindowVisible(primary) || turns%5==1)clipped=SetBars(false);
                            string status=BarStatus(primary!=IntPtr.Zero && pid!=0,clipped && primary!=IntPtr.Zero && Area(primary)==1,primary!=IntPtr.Zero && IsWindowVisible(primary));
                            if(live!=null && state!=status){live.SetValue("State",status);state=status;}
                        }catch(Exception){shell=0;clipped=false;}
                    };
                    timer.Tick+=delegate{check();};
                    timer.Start();Application.Run(app);
                }finally{
                    timer.Stop();listener.Dispose();
                    try{SetBars(true);}catch(Exception){}
                    if(live!=null){try{live.DeleteValue("Pid",false);}catch(Exception){}live.Dispose();}
                    app.Dispose();
                }
            }
        }
    }
}
}