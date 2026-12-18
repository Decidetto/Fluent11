using System.Collections.Generic;

namespace Fluent11Helper
{
    internal sealed class UnlockFlyoutContent
    {
        public UnlockFlyoutContent(string title, List<UnlockRow> items)
        {
            Title = title;
            Items = items;
        }

        public string Title { get; }
        public List<UnlockRow> Items { get; }
    }
}
