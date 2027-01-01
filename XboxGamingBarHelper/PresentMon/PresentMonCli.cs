using System;
using System.Collections.Generic;

namespace XboxGamingBarHelper.PresentMon
{
    internal static class PresentMonCli
    {
        internal static string BuildArguments(string sessionName, int pid, string gameExe, string lsfgExe, bool basicTracking = false)
        {
            string target = !string.IsNullOrEmpty(lsfgExe) && !string.IsNullOrEmpty(gameExe)
                ? $"--process_name \"{gameExe}\" --process_name \"{lsfgExe}\""
                : $"--process_id {pid}";

            // On newer Windows 11 builds display tracking yields no rows at all (PresentMon #748).
            // Basic tracking still reports frames and CPU time, without GPU time and frame types.
            string tracking = basicTracking ? "--no_track_display --no_track_gpu " : "--track_frame_type ";

            return $"--session_name {sessionName} " +
                   "--stop_existing_session --output_stdout --no_console_stats " +
                   tracking + "--terminate_on_proc_exit " + target;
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
