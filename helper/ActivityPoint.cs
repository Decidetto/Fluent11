using System;

namespace Fluent11Helper
{
    internal sealed class ActivityPoint
    {
        public DateTime? Time { get; set; }
        public double Fps { get; set; }
        public double FpsLow { get; set; }
        public double FpsLow01 { get; set; }
        public double Cpu { get; set; }
        public double Gpu { get; set; }
        public double Ram { get; set; }
        public double CpuTemp { get; set; }
        public double GpuTemp { get; set; }
        public double CpuPower { get; set; }
        public double GpuPower { get; set; }
    }
}
