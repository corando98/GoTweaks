using System;

namespace XboxGamingBarHelper.Services
{
    internal static class LegionSpaceRules
    {
        // The caller supplies the full image path from Windows. Require a folder boundary.
        internal static bool IsLegionSpacePath(string path, string programFiles)
        {
            if (string.IsNullOrEmpty(programFiles) || string.IsNullOrEmpty(path) ||
                path.Contains(@"\..\") || path.Contains("/")) return false;

            string lenovo = programFiles.TrimEnd('\\') + @"\Lenovo\";
            return path.StartsWith(lenovo + @"LegionSpace\", StringComparison.OrdinalIgnoreCase) ||
                   path.StartsWith(lenovo + @"Legion Space\", StringComparison.OrdinalIgnoreCase);
        }

        internal static int Status(bool? automatic, bool running)
        {
            if (running) return 5;
            if (!automatic.HasValue) return 2;
            return automatic.Value ? 1 : 0;
        }
    }
}
