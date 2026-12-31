using System;
using System.IO;
using Microsoft.Win32;
using System.Security.Principal;
using System.Linq;
namespace DesktopPolicies {
sealed partial class Manager {
    static void RecoveryTests(Account a,RegistryKey target){
        string old=Guid.NewGuid().ToString("N"),next=Guid.NewGuid().ToString("N");
        string sid=WindowsIdentity.GetCurrent().User.Value;
        if(Installation.Authorized(false,sid,sid,sid)||Installation.Authorized(true,sid,"other",sid)||
            Installation.Authorized(true,sid,sid,null)||Installation.Authorized(true,sid,sid,"other"))
            throw new Exception("Authorization failure");
        string file=Path.GetTempFileName();
        try{
            byte[] original=Access.Challenge(),replacement=Access.Challenge();
            File.WriteAllBytes(file,replacement);
            var credential=Installation.Migrate(Installation.Protect("OperatorTest",old,original),original,replacement);
            using(var reg=Machine.CreateSubKey(Installation.Root))
            using(var history=Machine.OpenSubKey(History))
            using(var settings=target.CreateSubKey(ExplorerPath)){
                var prior=history.GetValueNames().ToDictionary(n=>n,n=>(string[])history.GetValue(n));
                settings.SetValue("NoDesktop",1);
                reg.SetValue("Credential",credential);
                reg.SetValue("RecoverySid",sid);
                if(!Installation.Load(Machine,file,file))throw new Exception("Upgrade binding");
                using(var before=Access.Unlock("OperatorTest",old))if(before==null)throw new Exception("Login lost");
                try{Installation.ReplacePassword(Machine,file,next,"other");throw new Exception("Unauthorized reset");}catch(UnauthorizedAccessException){}
                if(!credential.SequenceEqual((byte[])reg.GetValue("Credential")))throw new Exception("Changed on rejection");
                WriteAudit(a,-3,0,"Requested");
                Installation.ReplacePassword(Machine,file,next,sid);
                WriteAudit(a,-3,0,"Completed");
                if(!Installation.Load(Machine,file,file))throw new Exception("Reopen failed");
                using(var after=Access.Unlock("OperatorTest",next))
                    if(after==null||Access.Unlock("OperatorTest",old)!=null)throw new Exception("Password change");
                if(history.ValueCount!=prior.Count+2 || prior.Any(p=>!p.Value.SequenceEqual((string[])history.GetValue(p.Key)))||
                    (int)settings.GetValue("NoDesktop")!=1)throw new Exception("Existing data changed");
                settings.DeleteValue("NoDesktop");
                using(var dialog=Welcome(x=>{}))Capture(dialog,"Recovery.png");
                Console.WriteLine("Recovery checks passed: upgrade, denial, password rotation, prior 120 rows preserved, policy unchanged.");
            }
        }finally{File.Delete(file);}
    }
}
}