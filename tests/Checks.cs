using System;
using DesktopPolicies;
class Checks {
    static void Main() {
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
