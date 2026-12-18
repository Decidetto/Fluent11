using System;
using System.Windows;

namespace Fluent11Helper
{
    public sealed class ActivityBar
    {
        public DateTime Start { get; }
        public DateTime End { get; }
        public bool IsDay { get; }
        public bool Clickable { get; }
        public GridLength Filled { get; }
        public GridLength Empty { get; }
        public string Tip { get; }

        public ActivityBar(double fraction, string tip, DateTime start, DateTime end, bool isDay, bool clickable)
        {
            Filled = new GridLength(fraction, GridUnitType.Star);
            Empty = new GridLength(1 - fraction, GridUnitType.Star);
            Tip = tip;
            Start = start;
            End = end;
            IsDay = isDay;
            Clickable = clickable;
        }
    }
}
