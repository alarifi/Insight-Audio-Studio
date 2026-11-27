namespace AudioStudio.Core.Models
{
    public class AudioAnalysisResult
    {
        public double IntegratedLoudnessLufs { get; set; }
        public double TruePeakDbfs { get; set; }
        public double SuggestedGainDb { get; set; }
    }
}
