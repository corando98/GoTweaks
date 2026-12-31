using System;

namespace XboxGamingBarHelper.Services
{
    internal enum SetupLaunch { Wait, Deployed, Packaged }

    internal static class HelperStartupRules
    {
        // An elevated deployed copy can verify a stamp made by the packaged
        // bootstrapper, but only package identity authorizes writing one.
        internal static string DeploymentVersion(string identity, bool selfCopy, string stamp, string expected)
        {
            if (!string.IsNullOrWhiteSpace(identity)) return identity;
            return selfCopy && !string.IsNullOrWhiteSpace(expected) && stamp == expected ? stamp : null;
        }

        internal static bool DeploymentNeeded(bool complete, string stamp, string identity) =>
            !complete || string.IsNullOrWhiteSpace(identity) || stamp != identity;

        internal static bool DeploymentSucceeded(bool complete, int failures, string stamp, string version) =>
            failures == 0 && !DeploymentNeeded(complete, stamp, version);

        internal static bool TaskPathMatches(string actual, string expected) =>
            string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase);

        internal static bool NeedsSetup(bool deploymentNeeded, bool taskConfigured, bool wedged) =>
            deploymentNeeded || !taskConfigured || wedged;

        internal static SetupLaunch ChooseSetupLaunch(bool setupActive, bool coolingDown, bool deploymentReady)
        {
            if (setupActive || coolingDown) return SetupLaunch.Wait;
            return deploymentReady ? SetupLaunch.Deployed : SetupLaunch.Packaged;
        }

        internal static bool CanReplace(string image, string deployed, string packaged, string legacy,
            bool sameSession, bool pipeResponds) =>
            sameSession && !pipeResponds && !string.IsNullOrEmpty(image) &&
            (TaskPathMatches(image, deployed) || TaskPathMatches(image, packaged) || TaskPathMatches(image, legacy));
    }
}
