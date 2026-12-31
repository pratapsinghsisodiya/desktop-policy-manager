using System;
using DesktopPolicies;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
class Checks {
    [STAThread] static void Main(string[] args) {
        if(args.Length==1 && args[0]=="--test-area"){Manager.AreaChild();return;}
        if(Access.Unlock("","")!=null || Access.Unlock("a|b","x")!=null || Access.Accept("bad"))throw new Exception("Gate failure");
        if(Access.Verify(Access.Challenge(),new byte[256]))throw new Exception("Bad signature accepted");
        Console.WriteLine("Empty credentials, malformed handoff and invalid proof rejected.");
        using(var key=new RSACng(2048)){
            var request=new CertificateRequest("CN=CI test",key,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1);
            using(var cert=request.CreateSelfSigned(DateTimeOffset.Now.AddHours(-1),DateTimeOffset.Now.AddDays(1))){
                var bytes=cert.Export(X509ContentType.Pfx,"dummy");
                using(var test=new X509Certificate2(bytes,"dummy",X509KeyStorageFlags.EphemeralKeySet)){
                    var input=Access.Challenge();
                    var proof=Access.Sign(test,input);
                    var mod=Convert.ToBase64String(key.ExportParameters(false).Modulus);
                    if(!Access.VerifyWith(mod,input,proof)||Access.Verify(input,proof)||Access.VerifyWith(mod,Access.Challenge(),proof))throw new Exception("Proof validation failed");
                }
            }
        }
        Console.WriteLine("Test key proof accepted, alternate key and replay rejected.");
        InstallTests.Run();
        if(Environment.GetEnvironmentVariable("DPM_FOREIGN")=="1")return;
        if(!Manager.MatchSession("A","A",false,true)||Manager.MatchSession("A","B",false,true)||
            Manager.MatchSession("A","A",true,true)||Manager.MatchSession("A","A",false,false))throw new Exception("Session check");
        if(Manager.BarStatus(false,true,false)!="Waiting for bar"||Manager.BarStatus(true,false,true)!="Still visible"||
            Manager.BarStatus(true,false,false)!="Fallback only"||Manager.BarStatus(true,true,true)!="Hidden (mask)")throw new Exception("Status check");
        Console.WriteLine("Session isolation and taskbar status tests passed.");
        Manager.RegistryTests();
        Manager.BarEventsTest();Manager.AreaTest();
        int[,] cases = { {-1,2,1}, {0,2,1}, {1,-1,-1}, {1,0,0}, {-1,0,1}, {0,-1,1} };
        for (int i=0; i<cases.GetLength(0); i++)
            if (Transition.Next(cases[i,0],cases[i,1]) != cases[i,2])
                throw new Exception("Unexpected transition "+i);
        int[,] reject = { {1,2}, {1,1}, {2,0}, {2,-1}, {3,0} };
        for (int i=0; i<reject.GetLength(0); i++) {
            try { Transition.Next(reject[i,0],reject[i,1]); }
            catch (InvalidOperationException) { continue; }
            throw new Exception("Unexpected write permission "+i);
        }
        foreach(int original in new[]{-1,0})
            foreach(int mask in new[]{1,4,24,1<<25,Transition.AllDrives}){
                if(Transition.DriveNext(original,-2,-2,Transition.AllDrives)!=67108863 ||
                   Transition.DriveNext(mask,original,mask,0)!=original) throw new Exception("Drive restore");
            }
        foreach(int[] bad in new[]{new[]{-1,-2,-2,4},new[]{4,-2,-2,0},new[]{4,-1,8,0},new[]{-1,0,0,1<<26},new[]{-2,0,0,4},new[]{4,2,4,0}}){
            try { Transition.DriveNext(bad[0],bad[1],bad[2],bad[3]); }
            catch(InvalidOperationException){continue;}
            throw new Exception("Unsafe drive change");
        }
        Console.WriteLine("Drive checks passed.");
        Console.WriteLine("11 policy transition checks passed. Production settings untouched.");
    }
}
