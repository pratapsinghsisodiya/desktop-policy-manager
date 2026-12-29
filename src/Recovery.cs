using System;
using System.Windows.Forms;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Threading;
using Microsoft.Win32;
namespace DesktopPolicies {
sealed partial class Manager {
    static void StartRecovery(){
        try{
            Process.Start(new ProcessStartInfo(Application.ExecutablePath,"--recover"){
                UseShellExecute=true,Verb="runas",WorkingDirectory=Installation.Folder});
        }catch(System.ComponentModel.Win32Exception ex){
            if(ex.NativeErrorCode!=1223)MessageBox.Show(ex.Message);
        }
    }
    static void Recovery(){
        bool first;
        using(var guard=new Mutex(true,@"Global\DesktopPolicyManager_v1",out first))
        using(var identity=WindowsIdentity.GetCurrent())
        using(var k=Machine.OpenSubKey(Installation.Root)){
            if(!first)throw new InvalidOperationException("Close the manager before resetting the password.");
            string registered=k==null?null:k.GetValue("RecoverySid") as string;
            if(!Access.Elevated() || String.IsNullOrEmpty(registered) || identity.User.Value!=registered)
                throw new UnauthorizedAccessException("Use the Windows administrator account designated by IT during setup.");
            var target=new Account{Name=Access.LoginName,Sid="Application account"};
            string verified=ConfirmWindowsPassword(identity.Name);
            if(!Installation.Authorized(Access.Elevated(),registered,identity.User.Value,verified)){
                WriteAudit(target,-3,0,"Cancelled or denied");
                MessageBox.Show("Password unchanged. IT verification did not complete.");return;
            }
            using(var dialog=Welcome(password=>{
                WriteAudit(target,-3,0,"Requested");
                try{Installation.ReplacePassword(Machine,Application.ExecutablePath,password,verified);}
                catch{WriteAudit(target,-3,0,"Failed");throw;}
                try{WriteAudit(target,-3,0,"Completed");}
                catch{MessageBox.Show("Password changed. Audit export could not be confirmed. Close Excel and reopen the manager.");return;}
                MessageBox.Show("Password changed. Open the manager again and sign in with the new password.");
            }))dialog.ShowDialog();
        }
    }
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct Prompt { public int size;public IntPtr parent;public string text,title;public IntPtr banner; }
    [DllImport("credui.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern uint CredUIPromptForWindowsCredentialsW(ref Prompt ui,uint error,ref uint package,IntPtr input,uint size,out IntPtr output,out uint length,ref int save,uint flags);
    [DllImport("credui.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern bool CredUnPackAuthenticationBufferW(uint flags,IntPtr input,uint size,IntPtr user,ref uint ul,IntPtr domain,ref uint dl,IntPtr password,ref uint pl);
    [DllImport("advapi32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern bool LogonUserW(string user,string domain,IntPtr password,int type,int provider,out IntPtr token);
    [DllImport("kernel32.dll",EntryPoint="CloseHandle")]
    static extern bool ReleaseToken(IntPtr token);
    static void ClearNative(IntPtr p,int n){
        if(p==IntPtr.Zero)return;
        for(int i=0;i<n;i++)Marshal.WriteByte(p,i,0);
        Marshal.FreeCoTaskMem(p);
    }
    static string ConfirmWindowsPassword(string account){
        var prompt=new Prompt{size=Marshal.SizeOf(typeof(Prompt)),title="Desktop Policy Manager",
            text="Verify "+account+" with its Windows password to reset the application password. Select Password under sign-in options."};
        uint package=0,length=0,ul=1024,dl=1024,pl=1024;
        int save=0;
        IntPtr data=IntPtr.Zero,user=IntPtr.Zero,domain=IntPtr.Zero,password=IntPtr.Zero,token=IntPtr.Zero;
        try{
            if(CredUIPromptForWindowsCredentialsW(ref prompt,0,ref package,IntPtr.Zero,0,out data,out length,ref save,0x1000)!=0)return null;
            user=Marshal.AllocCoTaskMem(2048);domain=Marshal.AllocCoTaskMem(2048);password=Marshal.AllocCoTaskMem(2048);
            if(!CredUnPackAuthenticationBufferW(1,data,length,user,ref ul,domain,ref dl,password,ref pl) || Marshal.ReadInt16(password)==0)return null;
            string name=Marshal.PtrToStringUni(user),realm=Marshal.PtrToStringUni(domain);
            int split=name.IndexOf('\\');
            if(split>=0){realm=name.Substring(0,split);name=name.Substring(split+1);}
            if(name.Contains("@"))realm=null;
            else if(String.IsNullOrEmpty(realm))realm=".";
            if(!LogonUserW(name,realm,password,2,0,out token))return null;
            using(var authenticated=new WindowsIdentity(token))return authenticated.User.Value;
        }finally{
            if(token!=IntPtr.Zero)ReleaseToken(token);
            ClearNative(password,2048);ClearNative(data,(int)length);
            ClearNative(user,2048);ClearNative(domain,2048);
        }
    }
}
}