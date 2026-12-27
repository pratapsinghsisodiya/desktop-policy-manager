using System;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Windows.Forms;
namespace DesktopPolicies {
sealed partial class Manager {
    [StructLayout(LayoutKind.Sequential)]
    struct AppBar {
        public uint size;
        public IntPtr window;
        public uint callback,edge;
        public int left,top,right,bottom;
        public IntPtr state;
    }
    [DllImport("shell32.dll")] static extern UIntPtr SHAppBarMessage(uint msg,ref AppBar data);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr FindWindow(string name,string title);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window,out uint pid);
    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint rights,bool inherit,uint pid);
    [DllImport("advapi32.dll")] static extern bool OpenProcessToken(IntPtr process,uint access,out IntPtr token);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
    Button taskButton;
    Label taskState;
    static AppBar LocalBar(Account a){
#if REGISTRY_TEST
        return new AppBar{window=new IntPtr(1)};
#else
        var bar=new AppBar{size=(uint)Marshal.SizeOf(typeof(AppBar)),window=FindWindow("Shell_TrayWnd",null)};
        uint pid;
        if(bar.window==IntPtr.Zero || GetWindowThreadProcessId(bar.window,out pid)==0)
            throw new InvalidOperationException("Windows taskbar unavailable.");
        IntPtr proc=OpenProcess(0x1000,false,pid),token=IntPtr.Zero;
        try{
            if(proc==IntPtr.Zero || !OpenProcessToken(proc,8,out token))
                throw new InvalidOperationException("Cannot verify the taskbar owner.");
            using(var who=new WindowsIdentity(token)){
                if(who.User.Value!=a.Sid)
                    throw new InvalidOperationException("Open the manager on the target user's desktop using separate administrator credentials.");
            }
        }finally{if(token!=IntPtr.Zero)CloseHandle(token);if(proc!=IntPtr.Zero)CloseHandle(proc);}
        return bar;
#endif
    }
    static int BarFlags(ref AppBar bar){
#if REGISTRY_TEST
        return testFlags;
#else
        return unchecked((int)SHAppBarMessage(4,ref bar).ToUInt64());
#endif
    }
    static bool RequestState(ref AppBar bar){
#if REGISTRY_TEST
        testFlags=bar.state.ToInt32();return true;
#else
        return SHAppBarMessage(10,ref bar)!=UIntPtr.Zero;
#endif
    }
    void RefreshBar(Account a){
        taskButton.Enabled=false;taskButton.Text="-";taskState.Text="-";
        if(a==null)return;
        try{
            var bar=LocalBar(a);
            bool hidden=(BarFlags(ref bar)&1)!=0;
            taskState.Text=hidden?"Auto-hide on":"Auto-hide off";
            taskButton.Text=hidden?"Disable":"Enable";taskButton.Enabled=true;
        }catch(Exception){taskState.Text="Other session / N/A";taskButton.Text="How to use";taskButton.Enabled=true;}
    }
    void ToggleBar(){
        var a=users.SelectedItem as Account;
        if(a==null || a.Sid==admin)return;
        try{
            var bar=LocalBar(a);
            bool before=(BarFlags(ref bar)&1)!=0;
            if(taskButton.Text!=(before?"Disable":"Enable")){RefreshBar(a);return;}
            if(!ConfirmAction(taskButton.Text+" taskbar auto-hide for "+a.Name+"?\r\nThe taskbar returns at the screen edge. This is a preference the user can change.","Taskbar"))return;
            bar=LocalBar(a);
            int flags=BarFlags(ref bar);
            if(((flags&1)!=0)!=before)throw new InvalidOperationException("Taskbar state changed. Try again.");
            bar.state=new IntPtr(flags^1);
            Record(a,-2,before?1:0,"Requested "+taskButton.Text);
            if(!RequestState(ref bar))throw new InvalidOperationException("Windows rejected the taskbar change.");
            for(int attempt=0;attempt<10 && ((BarFlags(ref bar)&1)!=0)==before;attempt++) System.Threading.Thread.Sleep(50);
            bar=LocalBar(a);
            if(((BarFlags(ref bar)&1)!=0)==before)
                throw new InvalidOperationException("Windows did not confirm the change. Check Settings > Personalization > Taskbar > Taskbar behaviors.");
            Record(a,-2,before?1:0,"Confirmed "+taskButton.Text);
            message.Text="Taskbar preference changed. Move the pointer away from the taskbar to test.";
        }catch(Exception e){MessageBox.Show(this,e.Message,"Taskbar auto-hide");}
        finally{RefreshBar(a);}
    }
}
}