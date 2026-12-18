using System;
using System.Collections.Generic;

namespace Fluent11Helper
{
    internal sealed class ActivityGameData
    {
        public Guid GameId { get; set; }
        public string Name { get; set; }
        public List<ActivitySessionData> Sessions { get; } = new List<ActivitySessionData>();
    }
}
