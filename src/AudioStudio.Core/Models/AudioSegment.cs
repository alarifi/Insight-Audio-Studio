using System;

namespace AudioStudio.Core.Models
{
    /// <summary>
    /// A half-open audio interval used by the trimmer. End is exclusive for
    /// processing purposes and must be greater than Start.
    /// </summary>
    public sealed class AudioSegment
    {
        public AudioSegment(TimeSpan start, TimeSpan end)
        {
            if (start < TimeSpan.Zero)
                start = TimeSpan.Zero;
            if (end <= start)
                throw new ArgumentException("Segment end must be greater than its start.", nameof(end));

            Start = start;
            End = end;
        }

        public TimeSpan Start { get; }
        public TimeSpan End { get; }
        public TimeSpan Duration => End - Start;
    }
}
