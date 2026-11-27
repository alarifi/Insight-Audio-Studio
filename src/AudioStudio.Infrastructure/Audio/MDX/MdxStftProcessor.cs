using System;
using System.Numerics;

namespace AudioStudio.Infrastructure.Audio.MDX
{
    public sealed class MdxSpectrogram
    {
        public int DimC { get; } = 4;
        public int DimF { get; }
        public int TotalFrames { get; }
        public float[,,] Data { get; }

        public MdxSpectrogram(int dimF, int totalFrames)
        {
            DimF = dimF;
            TotalFrames = totalFrames;
            Data = new float[4, dimF, totalFrames];
        }
    }

    /// <summary>
    /// يقوم بمعالجة الصوت وتحويله إلى الطيف المتردد STFT بصيغة مناسبة لنموذج MDX (Kim Vocal وغيرها).
    /// </summary>
    public sealed class MdxStftProcessor
    {
        private readonly MdxModelConfig _config;
        private readonly float[] _window;

        public MdxStftProcessor(MdxModelConfig config)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _window = CreateHannWindow(_config.NFft);
        }

        public MdxSpectrogram ComputeStft(float[] leftSamples, float[] rightSamples)
        {
            int padSize = _config.NFft / 2;
            float[] paddedLeft = PadSamples(leftSamples, padSize);
            float[] paddedRight = PadSamples(rightSamples, padSize);

            int nFft = _config.NFft;
            int hop = _config.HopLength;
            int dimF = _config.DimF;

            int totalFrames = Math.Max(1, (paddedLeft.Length - nFft) / hop + 1);
            var result = new MdxSpectrogram(dimF, totalFrames);

            for (int t = 0; t < totalFrames; t++)
            {
                int offset = t * hop;
                var segL = new Complex[nFft];
                var segR = new Complex[nFft];

                for (int i = 0; i < nFft; i++)
                {
                    int idx = offset + i;
                    float w = _window[i];
                    segL[i] = new Complex(idx < paddedLeft.Length ? paddedLeft[idx] * w : 0f, 0.0);
                    segR[i] = new Complex(idx < paddedRight.Length ? paddedRight[idx] * w : 0f, 0.0);
                }

                Complex[] fftL = FftHelper.Fft(segL);
                Complex[] fftR = FftHelper.Fft(segR);

                for (int f = 0; f < dimF; f++)
                {
                    result.Data[0, f, t] = (float)fftL[f].Real;
                    result.Data[1, f, t] = (float)fftR[f].Real;
                    result.Data[2, f, t] = (float)fftL[f].Imaginary;
                    result.Data[3, f, t] = (float)fftR[f].Imaginary;
                }
            }

            return result;
        }

        public float[] PrepareInputTensor(MdxSpectrogram spectrogram, int startFrame, int dimT)
        {
            int dimF = spectrogram.DimF;
            float[] tensorData = new float[4 * dimF * dimT];

            int totalFrames = spectrogram.TotalFrames;
            int idx = 0;

            for (int c = 0; c < 4; c++)
            {
                for (int f = 0; f < dimF; f++)
                {
                    for (int t = 0; t < dimT; t++)
                    {
                        int globalT = startFrame + t;
                        if (globalT < totalFrames)
                        {
                            tensorData[idx++] = spectrogram.Data[c, f, globalT];
                        }
                        else
                        {
                            tensorData[idx++] = 0f;
                        }
                    }
                }
            }

            return tensorData;
        }

        private static float[] CreateHannWindow(int length)
        {
            float[] window = new float[length];
            for (int i = 0; i < length; i++)
            {
                window[i] = (float)(0.5 * (1.0 - Math.Cos(2.0 * Math.PI * i / length)));
            }
            return window;
        }

        private static float[] PadSamples(float[] samples, int padSize)
        {
            float[] result = new float[samples.Length + padSize * 2];
            // Reflect pad start
            for (int i = 0; i < padSize; i++)
            {
                int srcIdx = Math.Min(samples.Length - 1, padSize - i);
                result[i] = srcIdx >= 0 ? samples[srcIdx] : 0f;
            }
            // Copy main
            Array.Copy(samples, 0, result, padSize, samples.Length);
            // Reflect pad end
            for (int i = 0; i < padSize; i++)
            {
                int srcIdx = Math.Max(0, samples.Length - 2 - i);
                result[padSize + samples.Length + i] = srcIdx < samples.Length ? samples[srcIdx] : 0f;
            }
            return result;
        }
    }
}
