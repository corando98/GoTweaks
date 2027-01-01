using LibreHardwareMonitor.Hardware;

namespace XboxGamingBarHelper.Performance.Sensors
{
    internal class GPUTemperatureSensor : HardwareSensor
    {
        // "GPU VR SoC" is another part of the chip. Where "GPU Core" is missing (AMD APUs), the value
        // comes from WindowsGpuTemperature.
        private static readonly string[] SensorNames = new[] { "GPU Core" };
        private static readonly HardwareType[] GpuTypes = new[] { HardwareType.GpuAmd, HardwareType.GpuNvidia, HardwareType.GpuIntel };

        public GPUTemperatureSensor() : base(SensorNames, GpuTypes, SensorType.Temperature)
        {
        }
    }
}
