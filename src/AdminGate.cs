using System;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Windows.Forms;

namespace DesktopPolicies {
internal static class AdminGate {
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct Prompt {
        public int size;
        public IntPtr parent;
        public string message, caption;
        public IntPtr banner;
    }
    [DllImport("credui.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern uint CredUIPromptForWindowsCredentialsW(ref Prompt info,uint error,ref uint package,
        IntPtr input,uint inputBytes,out IntPtr output,out uint bytes,IntPtr save,uint flags);
    [DllImport("credui.dll",CharSet=CharSet.Unicode,ExactSpelling=true,SetLastError=true)]
    static extern bool CredUnPackAuthenticationBufferW(uint flags,IntPtr blob,uint bytes,
        StringBuilder user,ref int users,StringBuilder domain,ref int domains,IntPtr secret,ref int chars);
    [DllImport("advapi32.dll",CharSet=CharSet.Unicode,ExactSpelling=true,SetLastError=true)]
    static extern bool LogonUserW(string user,string domain,IntPtr password,int type,int provider,out IntPtr token);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr token);

    internal static bool Matches(string expected,string domain,string user){
        if(string.IsNullOrWhiteSpace(user))return false;
        int pos=expected.IndexOf('\\');
        if(pos<1 || pos==expected.Length-1)return false;
        string home=expected.Substring(0,pos);
        string input=user.Contains("\\")?user:(String.IsNullOrEmpty(domain)?home:domain)+"\\"+user;
        if(input.StartsWith(@".\"))input=Environment.MachineName+input.Substring(1);
        return String.Equals(input,expected,StringComparison.OrdinalIgnoreCase);
    }
    internal static bool Allow(bool elevated,bool verified,string expected,string actual){
        return elevated && verified && !String.IsNullOrEmpty(expected) && expected==actual;
    }
    static void Clear(IntPtr p,int length){
        if(p==IntPtr.Zero)return;
        for(int i=0;i<length;i++)Marshal.WriteByte(p,i,0);
    }
    internal static bool Confirm(){
        using(var active=WindowsIdentity.GetCurrent()){
            bool elevated=new WindowsPrincipal(active).IsInRole(WindowsBuiltInRole.Administrator);
            if(!elevated || active.User==null || !Environment.UserInteractive)return false;
            string name=active.Name;
            var info=new Prompt{size=Marshal.SizeOf(typeof(Prompt)),caption="Desktop Policy Manager",
                message="Confirm the Windows administrator account "+name+" with its password. Cancel closes the manager."};
            const uint secureDesktop=0x1000, protectedCredentials=1;
            const int capacity=1024;
            uint package=0,bytes=0;
            IntPtr blob=IntPtr.Zero,password=IntPtr.Zero,token=IntPtr.Zero;
            try{
                uint status=CredUIPromptForWindowsCredentialsW(ref info,0,ref package,IntPtr.Zero,0,out blob,out bytes,IntPtr.Zero,secureDesktop);
                if(status==1223)return false;
                if(status!=0 || blob==IntPtr.Zero || bytes==0)throw new InvalidOperationException("Windows could not show the secure sign-in prompt. The manager will close.");
                int nu=capacity,nd=capacity,np=capacity;
                var user=new StringBuilder(nu);
                var domain=new StringBuilder(nd);
                password=Marshal.AllocCoTaskMem(capacity*2);
                Clear(password,capacity*2);
                if(CredUnPackAuthenticationBufferW(protectedCredentials,blob,bytes,user,ref nu,domain,ref nd,password,ref np)
                   && Matches(name,domain.ToString(),user.ToString()) && np>0 && np<=capacity && Marshal.ReadInt16(password)!=0
                   && Marshal.ReadInt16(password,(capacity-1)*2)==0){
                    int split=name.IndexOf('\\');
                    // Only authenticate the already elevated identity. Never impersonate a different user.
                    if(LogonUserW(name.Substring(split+1),name.Substring(0,split),password,2,0,out token) && token!=IntPtr.Zero){
                        using(var verified=new WindowsIdentity(token)){
                            if(Allow(elevated,verified.IsAuthenticated,active.User.Value,verified.User.Value))return true;
                        }
                    }
                }
            }finally{
                if(token!=IntPtr.Zero)CloseHandle(token);
                if(password!=IntPtr.Zero){Clear(password,capacity*2);Marshal.FreeCoTaskMem(password);}
                if(blob!=IntPtr.Zero){Clear(blob,checked((int)bytes));Marshal.FreeCoTaskMem(blob);}
            }
            MessageBox.Show("Sign-in failed. Use the Windows password for "+name+". The manager will close.","Desktop Policy Manager");
            return false;
        }
    }
}
}