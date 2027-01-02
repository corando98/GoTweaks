using Shared.Enums;
using XboxGamingBarHelper.Core;

namespace XboxGamingBarHelper.Settings
{
    internal sealed class LegionAutoOffToggleProperty : HelperProperty<bool, SettingsManager>
    {
        public LegionAutoOffToggleProperty(Function function, SettingsManager manager)
            : base(Load(function), null, function, manager)
        {
        }

        private static bool Load(Function function)
        {
            return LocalSettingsHelper.TryGetValue<bool>(function.ToString(), out var enabled) && enabled;
        }

        protected override void NotifyPropertyChanged(string propertyName = "")
        {
            LocalSettingsHelper.SetValue(Function.ToString(), Value);
            base.NotifyPropertyChanged(propertyName);
        }
    }
}
