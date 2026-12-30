using System;
using System.Windows.Forms;
using System.Diagnostics;
namespace DesktopPolicies {
sealed partial class Manager {
    internal static void AreaChild(){
        using(var f=new Form{ShowInTaskbar=false,Text="DPM synthetic region test"})
        using(var t=new Timer{Interval=15000}){
            f.Shown+=delegate{Console.WriteLine(f.Handle.ToInt64());Console.Out.Flush();};
            t.Tick+=delegate{f.Close();};t.Start();Application.Run(f);
        }
    }
    internal static void AreaTest(){
        using(var child=Process.Start(new ProcessStartInfo(Application.ExecutablePath,"--test-area"){UseShellExecute=false,RedirectStandardOutput=true}))
        using(var other=new Form()){
            var line=child.StandardOutput.ReadLineAsync();
            if(!line.Wait(7000))throw new Exception("Test window timeout");
            IntPtr probe=new IntPtr(long.Parse(line.Result));
            try{
                other.Show();int baseline=Area(other.Handle);
                if(Area(probe)!=0||!SetDrawingArea(probe,false))throw new Exception("Cross-process region could not be assigned");
                for(int i=0;i<20;i++){
                    ShowWindowAsync(probe,0);System.Threading.Thread.Sleep(25);
                    if(IsWindowVisible(probe))throw new Exception("Test window did not hide");
                    ShowWindowAsync(probe,4);System.Threading.Thread.Sleep(25);
                    if(!IsWindowVisible(probe)||Area(probe)!=1||Area(other.Handle)!=baseline||!IsWindowVisible(other.Handle))
                        throw new Exception("Mask did not persist at iteration "+i);
                }
                if(!SetDrawingArea(probe,true)||Area(probe)!=0)throw new Exception("Restoration failed");
                Console.WriteLine("Cross-process mask: 20 show cycles passed, second window unchanged and drawing region restored.");
            }finally{SetDrawingArea(probe,true);child.CloseMainWindow();}
        }
    }
}
}