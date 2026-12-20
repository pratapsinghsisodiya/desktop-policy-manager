using System;
using DesktopPolicies;
class Checks {
    static void Main() {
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
        Console.WriteLine("11 policy transition checks passed. No registry access.");
    }
}
