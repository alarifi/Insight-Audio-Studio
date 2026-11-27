namespace AudioStudio.Core.Models
{
    public class AudioEffectSettings
    {
        public int EffectStrengthPercent { get; set; } = 70;
        public int MovementSpeedPercent { get; set; } = 50; // Controls Hz for apulsator
        public int StereoWidthPercent { get; set; } = 80;
        public int EchoDepthPercent { get; set; } = 40;
        public int RoomSizePercent { get; set; } = 60;
        
        public int OriginalLevelPercent { get; set; } = 100;
        public int EffectLevelPercent { get; set; } = 70;

        public string MovementDirection { get; set; } = "Circular"; // L2R, R2L, Circular, Random, Fixed
        public int ManualPanPercent { get; set; } = 0; // -100 = left, 0 = center, +100 = right
        
        public string PresetName { get; set; } = "Custom";
    }
}
