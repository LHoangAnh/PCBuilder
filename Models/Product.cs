using System;
using System.Collections.Generic;

namespace PCZoneMVC.Models
{
    public class HardwareSpecs
    {
        public string? Socket { get; set; }
        public int Cores { get; set; }
        public int Threads { get; set; }
        public string? BaseClock { get; set; }
        public int TdpWatt { get; set; }
        public List<string> SupportedRam { get; set; } = new();
        public bool HasIntegratedGpu { get; set; }

        // Motherboard & RAM
        public string? RamType { get; set; }
        public int RamSlots { get; set; }
        public int MaxRamGb { get; set; }
        public string? FormFactor { get; set; }
        public int CapacityGb { get; set; }
        public int SpeedMhz { get; set; }
        public int ModuleCount { get; set; }

        // VGA & Case
        public int VramGb { get; set; }
        public int LengthMm { get; set; }
        public int RecommendedPsuWatt { get; set; }
        public List<string> SupportedMotherboards { get; set; } = new();
        public int MaxGpuLengthMm { get; set; }
        public int MaxCoolerHeightMm { get; set; }

        // PSU & Storage
        public int Wattage { get; set; }
        public string? Efficiency { get; set; }
        public string? Capacity { get; set; }
        public string? ReadSpeed { get; set; }
        public string? Interface { get; set; }
    }

    public class Product
    {
        public string Id { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty; // CPU, MAINBOARD, RAM, VGA, STORAGE, PSU, CASE
        public string Name { get; set; } = string.Empty;
        public decimal Price { get; set; }
        public int StockQuantity { get; set; } = 15;
        public string ImageUrl { get; set; } = string.Empty;
        public HardwareSpecs Specs { get; set; } = new();
    }
}
