using System;
using System.Collections.Generic;

namespace PCZoneMVC.Services.Patterns
{
    /// <summary>
    /// [DESIGN PATTERN: Factory Method - Cấp phát trình sinh mã Serial theo từng thương hiệu phần cứng]
    /// </summary>
    public abstract class SerialNumberGenerator
    {
        protected static readonly Random Rng = new();
        public abstract string BrandCode { get; }
        public abstract string GenerateOne();

        public List<string> GenerateBatch(int count)
        {
            int safeCount = Math.Clamp(count, 1, 200);
            var list = new List<string>(safeCount);
            for (int i = 0; i < safeCount; i++)
            {
                list.Add(GenerateOne());
            }
            return list;
        }
    }

    public class IntelSerialGenerator : SerialNumberGenerator
    {
        public override string BrandCode => "INTEL";
        public override string GenerateOne() => $"L{Rng.Next(100, 999)}H{Rng.Next(100000, 999999)}";
    }

    public class AmdSerialGenerator : SerialNumberGenerator
    {
        public override string BrandCode => "AMD";
        public override string GenerateOne() => $"9J{(char)('A' + Rng.Next(0, 26))}{Rng.Next(1000000, 9999999)}";
    }

    public class AsusSerialGenerator : SerialNumberGenerator
    {
        public override string BrandCode => "ASUS";
        public override string GenerateOne() => $"N{Rng.Next(1, 9)}M0CX{Rng.Next(100000, 999999)}";
    }

    public class MsiSerialGenerator : SerialNumberGenerator
    {
        public override string BrandCode => "MSI";
        public override string GenerateOne() => $"602-V{Rng.Next(100, 999)}-{Rng.Next(100000, 999999)}";
    }

    public class SamsungSerialGenerator : SerialNumberGenerator
    {
        public override string BrandCode => "SAMSUNG";
        public override string GenerateOne() => $"S{Rng.Next(1, 9)}B1NS0W{Rng.Next(100000, 999999)}";
    }

    public class StandardSerialGenerator : SerialNumberGenerator
    {
        public override string BrandCode => "STANDARD";
        public override string GenerateOne() => $"SN{DateTime.Now:yyMM}{Rng.Next(100000, 999999)}";
    }

    public interface ISerialGeneratorFactory
    {
        SerialNumberGenerator CreateGenerator(string productIdOrName);
    }

    public class SerialGeneratorFactory : ISerialGeneratorFactory
    {
        public SerialNumberGenerator CreateGenerator(string productIdOrName)
        {
            string key = (productIdOrName ?? string.Empty).ToLowerInvariant();
            if (key.Contains("intel")) return new IntelSerialGenerator();
            if (key.Contains("amd") || key.Contains("ryzen")) return new AmdSerialGenerator();
            if (key.Contains("asus") || key.Contains("rog") || key.Contains("tuf")) return new AsusSerialGenerator();
            if (key.Contains("msi")) return new MsiSerialGenerator();
            if (key.Contains("sam") || key.Contains("990") || key.Contains("980")) return new SamsungSerialGenerator();
            return new StandardSerialGenerator();
        }
    }
}
