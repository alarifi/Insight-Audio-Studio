namespace AudioStudio.Core.Models
{
    public class AudioEnhancementSettings
    {
        public bool AutoGain { get; set; } = true;
        public double ManualGainDb { get; set; } = 0.0;
        public bool NormalizeLoudness { get; set; } = false;
        public bool ApplyLimiter { get; set; } = true;

        public bool EnableNoiseReduction { get; set; } = false;
        public int NoiseReductionPercent { get; set; } = 65;

        public bool EnableVocalClarity { get; set; } = false;
        public int VocalClarityPercent { get; set; } = 70;

        public bool EnableHumRemoval { get; set; } = false;
        public int HumRemovalFreq { get; set; } = 50; // 50Hz or 60Hz

        public bool EnableDeclick { get; set; } = false;
        public int DeclickPercent { get; set; } = 50;

        public double ChannelBalance { get; set; } = 0.0; // -1.0 to 1.0 (left to right)
    }
}
