using System;
namespace DesktopPolicies {
    internal static class Transition {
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
