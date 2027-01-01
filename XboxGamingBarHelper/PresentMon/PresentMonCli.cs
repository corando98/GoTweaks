using System;
using System.Collections.Generic;

namespace XboxGamingBarHelper.PresentMon
{
    internal static class PresentMonCli
    {
        internal static string BuildArguments(string sessionName, int pid, string gameExe, string lsfgExe)
        {
            string target = !string.IsNullOrEmpty(lsfgExe) && !string.IsNullOrEmpty(gameExe)
                ? $"--process_name \"{gameExe}\" --process_name \"{lsfgExe}\""
                : $"--process_id {pid}";

            return $"--session_name {sessionName} " +
                   "--stop_existing_session --output_stdout --no_console_stats " +
                   "--track_frame_type --terminate_on_proc_exit " + target;
        }

        internal static IEnumerable<string> ParseSessionNames(string output)
        {
            foreach (var rawLine in output.Split('\n'))
            {
                string line = rawLine.Trim();
                if (!line.StartsWith("GoTweaks_PMon_", StringComparison.OrdinalIgnoreCase)) continue;
                int sp = line.IndexOfAny(new[] { ' ', '\t' });
                yield return sp > 0 ? line.Substring(0, sp) : line;
            }
        }
    }
}
