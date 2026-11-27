using System;
using System.IO;

namespace AudioStudio.Infrastructure.Audio.MDX
{
    public static class WavAudioIo
    {
        public static (float[] left, float[] right, int sampleRate) ReadWavStereo(string filePath)
        {
            using var fs = File.OpenRead(filePath);
            using var br = new BinaryReader(fs);

            // Read RIFF header
            string riff = new string(br.ReadChars(4));
            if (riff != "RIFF") throw new InvalidDataException("ملف غير صالح بصيغة WAV (مفقود RIFF).");
            br.ReadInt32(); // File size
            string wave = new string(br.ReadChars(4));
            if (wave != "WAVE") throw new InvalidDataException("ملف غير صالح بصيغة WAV (مفقود WAVE).");

            int sampleRate = 44100;
            int channels = 2;
            int bitsPerSample = 16;
            ushort audioFormat = 1;

            byte[]? audioData = null;

            while (fs.Position < fs.Length)
            {
                string chunkId = new string(br.ReadChars(4));
                int chunkSize = br.ReadInt32();

                if (chunkId == "fmt ")
                {
                    long startPos = fs.Position;
                    audioFormat = br.ReadUInt16();
                    channels = br.ReadUInt16();
                    sampleRate = br.ReadInt32();
                    br.ReadInt32(); // Byte rate
                    br.ReadUInt16(); // Block align
                    bitsPerSample = br.ReadUInt16();

                    long remaining = chunkSize - (fs.Position - startPos);
                    if (remaining > 0) fs.Seek(remaining, SeekOrigin.Current);
                }
                else if (chunkId == "data")
                {
                    audioData = br.ReadBytes(chunkSize);
                    break;
                }
                else
                {
                    fs.Seek(chunkSize, SeekOrigin.Current);
                }
            }

            if (audioData == null)
                throw new InvalidDataException("لم يتم العثور على كتلة بيانات الصوت data chunk في الملف.");

            int sampleCountPerChannel;
            float[] left;
            float[] right;

            if (audioFormat == 3 && bitsPerSample == 32)
            {
                // IEEE Float 32
                int totalSamples = audioData.Length / 4;
                sampleCountPerChannel = channels == 2 ? totalSamples / 2 : totalSamples;
                left = new float[sampleCountPerChannel];
                right = new float[sampleCountPerChannel];

                for (int i = 0; i < sampleCountPerChannel; i++)
                {
                    float l = BitConverter.ToSingle(audioData, (i * channels) * 4);
                    float r = channels == 2 ? BitConverter.ToSingle(audioData, (i * channels + 1) * 4) : l;
                    left[i] = l;
                    right[i] = r;
                }
            }
            else
            {
                // PCM 16-bit
                int totalSamples = audioData.Length / 2;
                sampleCountPerChannel = channels == 2 ? totalSamples / 2 : totalSamples;
                left = new float[sampleCountPerChannel];
                right = new float[sampleCountPerChannel];

                for (int i = 0; i < sampleCountPerChannel; i++)
                {
                    short lShort = BitConverter.ToInt16(audioData, (i * channels) * 2);
                    short rShort = channels == 2 ? BitConverter.ToInt16(audioData, (i * channels + 1) * 2) : lShort;
                    left[i] = lShort / 32768f;
                    right[i] = rShort / 32768f;
                }
            }

            return (left, right, sampleRate);
        }

        public static void WriteWavStereo16Bit(string filePath, float[] left, float[] right, int sampleRate = 44100)
        {
            int sampleCount = Math.Min(left.Length, right.Length);
            int channels = 2;
            int bitsPerSample = 16;
            int blockAlign = channels * (bitsPerSample / 8);
            int byteRate = sampleRate * blockAlign;
            int dataSize = sampleCount * blockAlign;

            using var fs = File.Create(filePath);
            using var bw = new BinaryWriter(fs);

            bw.Write(new[] { 'R', 'I', 'F', 'F' });
            bw.Write(36 + dataSize);
            bw.Write(new[] { 'W', 'A', 'V', 'E' });

            bw.Write(new[] { 'f', 'm', 't', ' ' });
            bw.Write(16); // Subchunk1Size for PCM
            bw.Write((short)1); // AudioFormat PCM
            bw.Write((short)channels);
            bw.Write(sampleRate);
            bw.Write(byteRate);
            bw.Write((short)blockAlign);
            bw.Write((short)bitsPerSample);

            bw.Write(new[] { 'd', 'a', 't', 'a' });
            bw.Write(dataSize);

            for (int i = 0; i < sampleCount; i++)
            {
                short l = (short)Math.Clamp((int)(left[i] * 32767.0f), short.MinValue, short.MaxValue);
                short r = (short)Math.Clamp((int)(right[i] * 32767.0f), short.MinValue, short.MaxValue);
                bw.Write(l);
                bw.Write(r);
            }
        }
    }
}
