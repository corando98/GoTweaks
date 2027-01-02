using System;
using System.Collections.Generic;

namespace XboxGamingBarHelper.Labs
{
    internal sealed class SteamProcessTree
    {
        private readonly Dictionary<uint, uint> parents = new Dictionary<uint, uint>();
        private uint steam;
        private readonly HashSet<uint> clients = new HashSet<uint>();

        public void Add(uint pid, uint parent, string file)
        {
            parents[pid] = parent;
            if (string.Equals(file, "steam.exe", StringComparison.OrdinalIgnoreCase))
                steam = pid;
            else if (string.Equals(file, "steamwebhelper.exe", StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(file, "gameoverlayui.exe", StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(file, "gameoverlayui64.exe", StringComparison.OrdinalIgnoreCase))
                clients.Add(pid);
        }

        public bool IsSteamOrChild(uint pid)
        {
            if (steam == 0) return false;
            // A parent may have exited and its PID may have been reused.
            for (int depth = 0; pid != 0 && depth < 32; depth++)
            {
                if (pid == steam || clients.Contains(pid)) return true;
                if (!parents.TryGetValue(pid, out pid)) break;
            }
            return false;
        }
    }
}
