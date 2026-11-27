using System;
using System.Numerics;

namespace AudioStudio.Infrastructure.Audio.MDX
{
    /// <summary>
    /// يقوم بإعادة بناء الصوت من طيف MDX (iSTFT) مع التراكب والتطبيع لتجنب الطقطقة أو التشويه الميكانيكي.
    /// </summary>
    public sealed class MdxIstftProcessor
    {
        private readonly MdxModelConfig _config;
        private readonly float[] _window;

        public MdxIstftProcessor(MdxModelConfig config)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _window = CreateHannWindow(_config.NFft);
        }

        public void AccumulateChunk(
            MdxSpectrogram accumulator,
            float[] frameWeights,
            float[] chunkTensor,
            int startFrame,
            int dimT)
        {
            int dimF = accumulator.DimF;
            int totalFrames = accumulator.TotalFrames;
            int idx = 0;

            for (int c = 0; c < 4; c++)
            {
                for (int f = 0; f < dimF; f++)
                {
                    for (int t = 0; t < dimT; t++)
                    {
                        float val = chunkTensor[idx++];
                        int globalT = startFrame + t;
                        if (globalT < totalFrames)
                        {
                            accumulator.Data[c, f, globalT] += val;
                            if (c == 0 && f == 0)
                            {
                                frameWeights[globalT] += 1.0f;
                            }
                        }
                    }
                }
            }
        }

        public (float[] left, float[] right) Reconstruct(
            MdxSpectrogram accumulator,
            float[] frameWeights,
            int originalSampleCount)
        {
            int nFft = _config.NFft;
            int hop = _config.HopLength;
            int dimF = accumulator.DimF;
            int totalFrames = accumulator.TotalFrames;
            float compensate = _config.Compensate;

            int bufferLength = (totalFrames - 1) * hop + nFft + nFft;
            float[] leftBuffer = new float[bufferLength];
            float[] rightBuffer = new float[bufferLength];
            float[] windowSum = new float[bufferLength];

            for (int t = 0; t < totalFrames; t++)
            {
                float wFrame = frameWeights[t] > 1e-6f ? frameWeights[t] : 1.0f;
                var specL = new Complex[nFft];
                var specR = new Complex[nFft];

                for (int f = 0; f < dimF; f++)
                {
                    float lReal = accumulator.Data[0, f, t] / wFrame * compensate;
                    float rReal = accumulator.Data[1, f, t] / wFrame * compensate;
                    float lImag = accumulator.Data[2, f, t] / wFrame * compensate;
                    float rImag = accumulator.Data[3, f, t] / wFrame * compensate;

                    specL[f] = new Complex(lReal, lImag);
                    specR[f] = new Complex(rReal, rImag);
                }

                // Ensure DC real
                specL[0] = new Complex(specL[0].Real, 0.0);
                specR[0] = new Complex(specR[0].Real, 0.0);

                // Hermitian symmetry for real signal reconstruction
                int nyquist = nFft / 2;
                for (int f = 1; f < nyquist; f++)
                {
                    if (f < dimF)
                    {
                        specL[nFft - f] = Complex.Conjugate(specL[f]);
                        specR[nFft - f] = Complex.Conjugate(specR[f]);
                    }
                    else
                    {
                        specL[f] = Complex.Zero;
                        specL[nFft - f] = Complex.Zero;
                        specR[f] = Complex.Zero;
                        specR[nFft - f] = Complex.Zero;
                    }
                }
                specL[nyquist] = Complex.Zero;
                specR[nyquist] = Complex.Zero;

                Complex[] frameL = FftHelper.Ifft(specL);
                Complex[] frameR = FftHelper.Ifft(specR);

                int offset = t * hop;
                for (int n = 0; n < nFft; n++)
                {
                    int idx = offset + n;
                    if (idx < bufferLength)
                    {
                        float w = _window[n];
                        leftBuffer[idx] += (float)frameL[n].Real * w;
                        rightBuffer[idx] += (float)frameR[n].Real * w;
                        windowSum[idx] += w * w;
                    }
                }
            }

            // Window normalization to eliminate clicks/clipping
            for (int i = 0; i < bufferLength; i++)
            {
                if (windowSum[i] > 1e-7f)
                {
                    leftBuffer[i] /= windowSum[i];
                    rightBuffer[i] /= windowSum[i];
                }
            }

            // Remove initial padding (nFft / 2) and match original length
            int padSize = nFft / 2;
            float[] leftOut = new float[originalSampleCount];
            float[] rightOut = new float[originalSampleCount];

            for (int i = 0; i < originalSampleCount; i++)
            {
                int srcIdx = padSize + i;
                leftOut[i] = srcIdx < bufferLength ? Clamp(leftBuffer[srcIdx]) : 0f;
                rightOut[i] = srcIdx < bufferLength ? Clamp(rightBuffer[srcIdx]) : 0f;
            }

            return (leftOut, rightOut);
        }

        private static float Clamp(float sample)
        {
            if (sample > 1.0f) return 1.0f;
            if (sample < -1.0f) return -1.0f;
            return sample;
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
    }
}
