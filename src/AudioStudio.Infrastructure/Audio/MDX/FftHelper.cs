using System;
using System.Numerics;

namespace AudioStudio.Infrastructure.Audio.MDX
{
    /// <summary>
    /// محرك FFT عالي الأداء يدعم تحويلات الفورييه السريعة للأبعاد المطلوبة لـ MDX (بما في ذلك 6144 = 3 * 2048 وأي أبعاد أخرى).
    /// </summary>
    public static class FftHelper
    {
        public static Complex[] Fft(Complex[] input)
        {
            int n = input.Length;
            if (n == 0) return Array.Empty<Complex>();

            if (n == 6144)
            {
                return Fft3TimesPowerOf2(input, 2048);
            }

            if ((n & (n - 1)) == 0)
            {
                var copy = (Complex[])input.Clone();
                FftRadix2InPlace(copy);
                return copy;
            }

            if (n % 3 == 0 && ((n / 3) & ((n / 3) - 1)) == 0)
            {
                return Fft3TimesPowerOf2(input, n / 3);
            }

            return FftDftFallback(input);
        }

        public static Complex[] Ifft(Complex[] input)
        {
            int n = input.Length;
            if (n == 0) return Array.Empty<Complex>();

            var conjInput = new Complex[n];
            for (int i = 0; i < n; i++)
            {
                conjInput[i] = Complex.Conjugate(input[i]);
            }

            var forward = Fft(conjInput);
            double scale = 1.0 / n;

            var output = new Complex[n];
            for (int i = 0; i < n; i++)
            {
                var c = Complex.Conjugate(forward[i]);
                output[i] = new Complex(c.Real * scale, c.Imaginary * scale);
            }

            return output;
        }

        private static Complex[] Fft3TimesPowerOf2(Complex[] input, int m)
        {
            int n = m * 3;
            var f0 = new Complex[m];
            var f1 = new Complex[m];
            var f2 = new Complex[m];

            for (int i = 0; i < m; i++)
            {
                f0[i] = input[i * 3];
                f1[i] = input[i * 3 + 1];
                f2[i] = input[i * 3 + 2];
            }

            FftRadix2InPlace(f0);
            FftRadix2InPlace(f1);
            FftRadix2InPlace(f2);

            var output = new Complex[n];
            double angleStep = -2.0 * Math.PI / n;

            for (int k = 0; k < n; k++)
            {
                int modK = k & (m - 1);
                double angle = angleStep * k;
                var w1 = new Complex(Math.Cos(angle), Math.Sin(angle));
                var w2 = w1 * w1;

                output[k] = f0[modK] + w1 * f1[modK] + w2 * f2[modK];
            }

            return output;
        }

        private static void FftRadix2InPlace(Complex[] buffer)
        {
            int n = buffer.Length;
            int shift = 1 + (int)Math.Log2(n);

            // Bit reversal
            int j = 0;
            for (int i = 1; i < n; i++)
            {
                int bit = n >> 1;
                while ((j & bit) != 0)
                {
                    j ^= bit;
                    bit >>= 1;
                }
                j ^= bit;

                if (i < j)
                {
                    (buffer[i], buffer[j]) = (buffer[j], buffer[i]);
                }
            }

            // Cooley-Tukey
            for (int len = 2; len <= n; len <<= 1)
            {
                double angle = -2.0 * Math.PI / len;
                var wLen = new Complex(Math.Cos(angle), Math.Sin(angle));
                int halfLen = len >> 1;

                for (int i = 0; i < n; i += len)
                {
                    var w = Complex.One;
                    for (int k = 0; k < halfLen; k++)
                    {
                        var u = buffer[i + k];
                        var v = buffer[i + k + halfLen] * w;
                        buffer[i + k] = u + v;
                        buffer[i + k + halfLen] = u - v;
                        w *= wLen;
                    }
                }
            }
        }

        private static Complex[] FftDftFallback(Complex[] input)
        {
            int n = input.Length;
            var output = new Complex[n];
            double angleStep = -2.0 * Math.PI / n;

            for (int k = 0; k < n; k++)
            {
                var sum = Complex.Zero;
                for (int t = 0; t < n; t++)
                {
                    double angle = angleStep * k * t;
                    sum += input[t] * new Complex(Math.Cos(angle), Math.Sin(angle));
                }
                output[k] = sum;
            }
            return output;
        }
    }
}
