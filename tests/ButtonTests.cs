using System.Linq;
using System.IO.Compression;
using System.Xml.Linq;
using System;
using Microsoft.Win32;
using System.Windows.Forms;
namespace DesktopPolicies {
sealed partial class Manager {
    
    internal static void BarEventsTest(){
        using(var probe=new Form{ShowInTaskbar=false,Opacity=0.01})
        using(var other=new Form{ShowInTaskbar=false,Opacity=0.01})
        using(var monitor=new BarMonitor()){
            monitor.TestWindow=probe.Handle;
            monitor.Watch((uint)System.Diagnostics.Process.GetCurrentProcess().Id);
            if(!monitor.Listening)throw new Exception("No window events");
            other.Show();

            for(int i=0;i<20;i++){
                int previous=monitor.Hits;ShowWindowAsync(probe.Handle,4);
                var watch=System.Diagnostics.Stopwatch.StartNew();
                while(watch.ElapsedMilliseconds<2000 && (monitor.Hits<=previous||IsWindowVisible(probe.Handle))){
                    Application.DoEvents();System.Threading.Thread.Sleep(2);
                }
                if(IsWindowVisible(probe.Handle)||monitor.Hits<=previous||!IsWindowVisible(other.Handle))throw new Exception("Window event isolation "+i);
            }
            monitor.Dispose();ShowWindowAsync(probe.Handle,4);
            for(int i=0;i<15;i++){Application.DoEvents();System.Threading.Thread.Sleep(5);}
            if(!IsWindowVisible(probe.Handle))throw new Exception("Restore failed");
            Console.WriteLine("20 test-window reveals passed; second window unaffected; visibility restored.");
        }
    }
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
                Button b=i<13?d.actions[i]:i==13?d.driveAction:d.taskButton;
                if(i==14 && b.Text!=(Startup(target)==null?"Disable":"Enable"))throw new Exception("Taskbar action label");
                if(!b.Enabled)throw new Exception("Disabled row "+i);
                d.approve=yes;b.PerformClick();
                if(d.prompts!=count+1)throw new Exception("Wrong confirmation count "+i);
            };
            Action<int> expect=mask=>{
                for(int j=0;j<13;j++){
                    int want=(mask&(1<<j))!=0?1:-1;
                    if(State(target,j)!=want||State(other,j)!=-1||Backup(a,j)!=(want==1?-1:2))throw new Exception("Mismatch "+j+" mask "+mask);
                }
                if(DriveState(a)!=((mask&8192)!=0?67108863:-1))throw new Exception("Drive mismatch");
                if(Startup(target)!=((mask&16384)!=0?BarCommand:null) || Startup(other)!=null)throw new Exception("Startup registration mismatch");
            };
            for(int i=0;i<15;i++){
                click(i,false);expect(0);
                click(i,true);expect(1<<i);
                d.UpdateRows();
                click(i,false);expect(1<<i);
                click(i,true);expect(0);
            }
            int all=0;
            for(int i=0;i<15;i++){click(i,true);all|=1<<i;expect(all);}
            for(int i=0;i<15;i++){int r=(i*7)%15;click(r,true);all&=~(1<<r);expect(all);}
            if(d.prompts!=90)throw new Exception("Missing click");
            using(var stream=System.IO.File.OpenRead(AuditFile))
            using(var zip=new ZipArchive(stream,ZipArchiveMode.Read))
            using(var sheet=zip.GetEntry("xl/worksheets/sheet1.xml").Open()){
                var doc=XDocument.Load(sheet);
                var ns=doc.Root.Name.Namespace;
                var rows=doc.Descendants(ns+"row").Skip(1).Select(row=>row.Elements(ns+"c").Select(c=>c.Value).ToArray()).ToArray();
                if(rows.Length!=120 || rows.Any(r=>r.Length!=10 || r[4]!="OperatorTest" || r[5]!=a.Name || r[9]!=a.Sid || r[3]=="" || r[0]=="") ||
                   rows.Count(r=>r[7]=="Enable")!=60 || rows.Count(r=>r[8]=="Requested")!=60 ||
                   rows.Select(r=>r[6]).Distinct().Count()!=15)throw new Exception("Invalid audit export");
                Console.WriteLine("120 audit rows verified across all 15 actions.");
            }
            Console.WriteLine("90 WinForms clicks passed: isolated registry, injected answers and isolated taskbar startup entries. No desktop enforcement claim.");
        }
    }
}
}