using System;

namespace Fluent11Helper
{
    public sealed class ActivityFlyoutRow
    {
        public Guid GameId { get; }
        public string Name { get; }
        public string Cover { get; }
        public string Time { get; }
        public string Duration { get; }

        public ActivityFlyoutRow(Guid gameId, string name, string cover, string time, string duration)
        {
            GameId = gameId;
            Name = name;
            Cover = cover;
            Time = time;
            Duration = duration;
        }
    }
}
