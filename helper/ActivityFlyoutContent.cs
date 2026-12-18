using System.Collections.Generic;

namespace Fluent11Helper
{
    public sealed class ActivityFlyoutContent
    {
        public string Title { get; }
        public List<ActivityFlyoutRow> Items { get; }

        public ActivityFlyoutContent(string title, List<ActivityFlyoutRow> items)
        {
            Title = title;
            Items = items;
        }
    }
}
