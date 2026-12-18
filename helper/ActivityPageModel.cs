using System.Collections.Generic;
using System.ComponentModel;

namespace Fluent11Helper
{
    public class ActivityPageModel : INotifyPropertyChanged
    {
        public string PeriodTitle { get; set; }
        public string TotalText { get; set; }
        public bool CanGoNext { get; set; }
        public bool HasData { get; set; }
        public bool IsFilterActive { get; set; }
        public string EmptyText { get; set; }
        public List<ActivityBar> Bars { get; set; } = new List<ActivityBar>();
        public string AxisStart { get; set; }
        public string AxisEnd { get; set; }
        public List<ActivityGame> Games { get; set; } = new List<ActivityGame>();
        public ActivityGame SelectedGame { get; set; }
        public ActivitySession SelectedSession { get; set; }

        public event PropertyChangedEventHandler PropertyChanged;

        public void Notify(string property)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));
        }
    }
}
