namespace AudioStudio.Core.Enums
{
    public enum JobStatus
    {
        Idle = 0,
        ExtractingAudio = 1,
        SeparatingVocals = 2,
        Transcribing = 3,
        Completed = 4,
        Failed = 5
    }
}
