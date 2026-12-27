using System;
using Microsoft.Win32;
using System.Windows.Forms;
namespace DesktopPolicies {
sealed partial class Manager {
    
    bool approve;
    int prompts;
    bool TestConfirm(string text,string title){
        if(!text.Contains("TEST-PC") || string.IsNullOrEmpty(title))throw new Exception("Target missing");
        prompts++;return approve;
    }
    static void ButtonTests(Account a,RegistryKey target,RegistryKey other){
        using(var d=new Manager()){
            d.ShowInTaskbar=false;d.Opacity=0;d.Show();
            d.users.Items.Add(a);d.users.SelectedIndex=0;
            Action<int,bool> click=(i,yes)=>{
                int count=d.prompts;
                Button b=i<11?d.actions[i]:i==11?d.driveAction:d.taskButton;
                if(!b.Enabled)throw new Exception("Disabled row "+i);
                d.approve=yes;b.PerformClick();
                if(d.prompts!=count+1)throw new Exception("Wrong confirmation count "+i);
            };
            Action<int> expect=mask=>{
                for(int j=0;j<11;j++){
                    int want=(mask&(1<<j))!=0?1:-1;
                    if(State(target,j)!=want||State(other,j)!=-1||Backup(a,j)!=(want==1?-1:2))throw new Exception("Mismatch "+j+" mask "+mask);
                }
                if(DriveState(a)!=((mask&2048)!=0?67108863:-1))throw new Exception("Drive mismatch");
                if(Startup(target)!=((mask&4096)!=0?BarCommand:null) || Startup(other)!=null)throw new Exception("Startup registration mismatch");
            };
            for(int i=0;i<13;i++){
                click(i,false);expect(0);
                click(i,true);expect(1<<i);
                d.UpdateRows();
                click(i,false);expect(1<<i);
                click(i,true);expect(0);
            }
            int all=0;
            for(int i=0;i<13;i++){click(i,true);all|=1<<i;expect(all);}
            for(int i=0;i<13;i++){int r=(i*5)%13;click(r,true);all&=~(1<<r);expect(all);}
            if(d.prompts!=78)throw new Exception("Missing click");
            Console.WriteLine("78 WinForms clicks passed: isolated registry, injected answers and isolated taskbar startup entries. No desktop enforcement claim.");
        }
    }
}
}