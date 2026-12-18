using System;
using System.Collections.Generic;

namespace Fluent11Helper
{
    internal sealed class ActivitySessionData
    {
        public string Path { get; set; }
        public int Index { get; set; }
        public int ConfigurationId { get; set; } = -1;
        public Guid SourceId { get; set; }
        public List<Guid> PlatformIds { get; set; }
        public string SourceName { get; set; }
        public DateTime Start { get; set; }
        public ulong Seconds { get; set; }
        public double AvgFps { get; set; }
        public double AvgFpsLow { get; set; }
        public double MaxCpuTemp { get; set; }
        public double MaxGpuTemp { get; set; }
    }
}
