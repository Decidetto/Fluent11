using System.Collections.Generic;
using System.ComponentModel;

namespace Fluent11Helper
{
    public class ActivityGameModel : INotifyPropertyChanged
    {
        public string Name { get; set; }
        public string Cover { get; set; }
        public string PlayTimeText { get; set; }
        public string PlayniteTimeTip { get; set; }
        public string SessionsText { get; set; }
        public string FirstText { get; set; }
        public string LastText { get; set; }
        public bool HasData { get; set; } = true;
        public string EmptyText { get; set; }
        public List<ActivityBar> Bars { get; set; } = new List<ActivityBar>();
        public string AxisStart { get; set; }
        public string AxisEnd { get; set; }
        public List<ActivitySession> Sessions { get; set; } = new List<ActivitySession>();

        public event PropertyChangedEventHandler PropertyChanged;

        public void Notify(string property)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));
        }
    }
}
