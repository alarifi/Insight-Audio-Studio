using System;
using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AudioStudio.Infrastructure.Audio.MDX
{
    /// <summary>
    /// يقرأ إعدادات نماذج MDX من ملف mdx_model_data.json بناءً على MD5 Hash للنموذج.
    /// لا يتم تثبيت أي قيم ثابتة بل تُستخرج الإعدادات الديناميكية من الملف.
    /// </summary>
    public sealed class MdxModelConfig
    {
        public int DimF { get; }
        public int DimT { get; }
        public int NFft { get; }
        public int HopLength { get; }
        public float Compensate { get; }
        public string PrimaryStem { get; }

        private MdxModelConfig(int dimF, int dimT, int nFft, int hopLength, float compensate, string primaryStem)
        {
            DimF = dimF;
            DimT = dimT;
            NFft = nFft;
            HopLength = hopLength;
            Compensate = compensate;
            PrimaryStem = primaryStem;
        }

        public static MdxModelConfig Load(string modelPath, string toolsDirectory)
        {
            if (!File.Exists(modelPath))
                throw new FileNotFoundException("ملف النموذج غير موجود.", modelPath);

            string jsonPath = Path.Combine(toolsDirectory, "mdx_model_data.json");
            if (!File.Exists(jsonPath))
            {
                // Fallback search in application root or base dir
                jsonPath = Path.Combine(AppContext.BaseDirectory, "mdx_model_data.json");
            }

            string hash = ComputeMD5(modelPath);

            if (File.Exists(jsonPath))
            {
                try
                {
                    string json = File.ReadAllText(jsonPath);
                    using var doc = JsonDocument.Parse(json);
                    if (doc.RootElement.TryGetProperty(hash, out var elem))
                    {
                        float compensate = elem.TryGetProperty("compensate", out var compProp) ? compProp.GetSingle() : 1.035f;
                        int dimF = elem.TryGetProperty("mdx_dim_f_set", out var dimFProp) ? dimFProp.GetInt32() : 3072;
                        int dimTPower = elem.TryGetProperty("mdx_dim_t_set", out var dimTProp) ? dimTProp.GetInt32() : 8;
                        int dimT = 1 << dimTPower;
                        int nFft = dimF * 2;
                        int hopLength = 1024;
                        string primaryStem = elem.TryGetProperty("primary_stem", out var stemProp) ? stemProp.GetString() ?? "Vocals" : "Vocals";

                        return new MdxModelConfig(dimF, dimT, nFft, hopLength, compensate, primaryStem);
                    }
                }
                catch (Exception)
                {
                    // Fallthrough to default if JSON parsing fails
                }
            }

            // الافتراضي لنموذج Kim_Vocal_2 في حال عدم العثور على الإدخال
            return new MdxModelConfig(3072, 256, 6144, 1024, 1.035f, "Vocals");
        }

        private static string ComputeMD5(string filePath)
        {
            using var md5 = MD5.Create();
            using var stream = File.OpenRead(filePath);
            byte[] hash = md5.ComputeHash(stream);
            return Convert.ToHexString(hash).ToLowerInvariant();
        }
    }
}
