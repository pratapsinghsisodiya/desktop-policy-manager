using System;
using DesktopPolicies;
class Checks {
    [STAThread] static void Main() {
        if(!AdminGate.Matches(@"PC\Admin","PC","admin") ||
           !AdminGate.Matches(@"PC\Admin","",@"PC\Admin") ||
           AdminGate.Matches(@"PC\Admin","OTHER","admin") ||
           AdminGate.Matches(@"PC\Admin","PC","") ||
           AdminGate.Matches(@"PC\Admin","PC","guest"))throw new Exception("Account checks failed");
        for(int i=0;i<8;i++)
            if(AdminGate.Allow((i&1)!=0,(i&2)!=0,"A",(i&4)!=0?"A":"B")!=(i==7))throw new Exception("Identity gate failed");
        Console.WriteLine("13 account and authorization logic checks passed. Secure desktop prompt requires manual testing.");
        Manager.RegistryTests();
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
