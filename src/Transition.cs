using System;
namespace DesktopPolicies {
    internal static class Transition {
        public const int AllDrives = (1<<26)-1;
        public static int DriveNext(int current, int saved, int expected, int requested) {
            if ((current==-1 || current==0) && requested>0 && requested<=AllDrives)
                return requested;
            if (current>0 && current<=AllDrives && current==expected &&
                (saved==-1 || saved==0) && requested==0) return saved;
            throw new InvalidOperationException("Protected drive setting. Check the original policy or backup.");
        }
        // -1 means missing, 0 explicitly disabled, 1 enabled, 2 unknown.
        public static bool Allowed(int current, int backup) {
            return current == -1 || current == 0 ||
                (current == 1 && (backup == -1 || backup == 0));
        }
        public static int Next(int current, int backup) {
            if (!Allowed(current, backup))
                throw new InvalidOperationException("Unsupported value or missing recovery record.");
            return current == 1 ? backup : 1;
        }
    }
}
