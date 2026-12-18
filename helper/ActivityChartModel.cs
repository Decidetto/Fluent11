using System.ComponentModel;

namespace Fluent11Helper
{
    public class ActivityChartModel : INotifyPropertyChanged
    {
        public bool HasChart { get; set; }
        public string EmptyText { get; set; }
        public string Title { get; set; } = "Session";
        public string Start { get; set; }
        public string End { get; set; }
        public string TopText { get; set; }
        public string MiddleText { get; set; }
        public string BottomText { get; set; }
        public string Legend1 { get; set; }
        public string Legend2 { get; set; }
        public string Legend3 { get; set; }
        public string Hardware { get; set; } = string.Empty;

        public event PropertyChangedEventHandler PropertyChanged;

        public void Notify(string property)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));
        }
    }
}
