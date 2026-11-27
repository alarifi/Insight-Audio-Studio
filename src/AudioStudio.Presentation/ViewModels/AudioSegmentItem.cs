using System;
using AudioStudio.Presentation.Helpers;

namespace AudioStudio.Presentation.ViewModels
{
    public sealed class AudioSegmentItem : ViewModelBase
    {
        public AudioSegmentItem(int number, TimeSpan start, TimeSpan end)
        {
            Number = number;
            Start = start;
            End = end;
        }

        public int Number { get; }

        private TimeSpan _start;
        public TimeSpan Start
        {
            get => _start;
            set
            {
                if (SetProperty(ref _start, value))
                {
                    OnPropertyChanged(nameof(StartText));
                    OnPropertyChanged(nameof(DurationText));
                }
            }
        }

        private TimeSpan _end;
        public TimeSpan End
        {
            get => _end;
            set
            {
                if (SetProperty(ref _end, value))
                {
                    OnPropertyChanged(nameof(EndText));
                    OnPropertyChanged(nameof(DurationText));
                }
            }
        }

        public string StartText => TimecodeFormatter.Format(Start);
        public string EndText => TimecodeFormatter.Format(End);
        public string DurationText => TimecodeFormatter.Format(End > Start ? End - Start : TimeSpan.Zero);
    }
}
