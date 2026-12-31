using System;
using System.Diagnostics;
using System.Windows.Forms;
using System.Security.Principal;
using Microsoft.Win32;
namespace DesktopPolicies {
sealed partial class Manager {
    internal static bool MatchSession(string selected,string actual,bool elevated,bool configured){
        return !elevated && configured && !string.IsNullOrEmpty(selected) && selected==actual;
    }
    static void ActivateForSession(string selected){
        using(var current=WindowsIdentity.GetCurrent()){
            if(!MatchSession(selected,current.User.Value,Access.Elevated(),Startup(Registry.CurrentUser)==BarCommand))return;
        }
        EnsureHelper();
    }
#if !REGISTRY_TEST
    // One on-demand, non-elevated launch in the target's existing interactive session.
    // No trigger, password or retained task. The ordinary sign-in entry handles later sessions.
    static void StartOperatorHelper(Account a){
        if(HelperStatus(a)!="Not running")return;
        string sid=new SecurityIdentifier(a.Sid).Value;
        string name="Desktop Policy Manager - session start "+Guid.NewGuid().ToString("N");
        dynamic folder=null;
        bool registered=false;
        try{
            dynamic service=Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service",true));
            service.Connect();
            folder=service.GetFolder("\\");
            dynamic def=service.NewTask(0);
            def.RegistrationInfo.Description="Start the desktop taskbar helper once for the selected signed-in user.";
            def.Principal.UserId=sid;
            def.Principal.LogonType=3;
            def.Principal.RunLevel=0;
            def.Settings.DisallowStartIfOnBatteries=false;
            def.Settings.StopIfGoingOnBatteries=false;
            def.Settings.ExecutionTimeLimit="PT0S";
            dynamic action=def.Actions.Create(0);
            action.Path=Installation.PathToApp;
            action.Arguments="--activate-bar "+sid;
            action.WorkingDirectory=Installation.Folder;
            dynamic task=folder.RegisterTaskDefinition(name,def,2,sid,null,3,null);
            registered=true;
            task.Run(null);
            for(int i=0;i<40;i++){
                System.Threading.Thread.Sleep(100);
                if(HelperStatus(a)!="Not running")return;
            }
            throw new InvalidOperationException("No live status received.");
        }catch(Exception ex){
            throw new InvalidOperationException("Hiding is saved, but immediate activation was not confirmed. Open the installed app normally in the selected user's desktop. "+ex.Message);
        }finally{
            if(registered){
                try{folder.DeleteTask(name,0);}
                catch(Exception){MessageBox.Show("Ask IT to remove the temporary launch task: "+name);}
            }
        }
    }
#endif
}
}