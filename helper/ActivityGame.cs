using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;

namespace Fluent11Helper
{
    public sealed class ActivityGame : INotifyPropertyChanged
    {
        private bool isSelected;

        public Guid GameId { get; }
        public string Name { get; }
        public string Cover { get; }
        public ulong Seconds { get; }
        public string TimeText { get; }
        public string SessionsText { get; }
        public List<ActivitySession> Sessions { get; }

        public bool IsSelected
        {
            get { return isSelected; }
            set
            {
                if (isSelected != value)
                {
                    isSelected = value;
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsSelected)));
                }
            }
        }

        public event PropertyChangedEventHandler PropertyChanged;

        public ActivityGame(Guid gameId, string name, string cover, ulong seconds, List<ActivitySession> sessions)
        {
            GameId = gameId;
            Name = name;
            Cover = cover;
            Seconds = seconds;
            TimeText = GameText.Time(seconds);
            Sessions = sessions;
            SessionsText = sessions.Count == 1 ? "1 session" : sessions.Count.ToString("N0", CultureInfo.CurrentCulture) + " sessions";
        }
    }
}
