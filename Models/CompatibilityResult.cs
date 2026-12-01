using System;
using System.Collections.Generic;

namespace PCZoneMVC.Models
{
    public class BuildPartsSelection
    {
        public Product? CPU { get; set; }
        public Product? MAINBOARD { get; set; }
        public Product? RAM { get; set; }
        public int RamQuantity { get; set; } = 1;
        public Product? VGA { get; set; }
        public Product? STORAGE { get; set; } // SSD Boot (Cố định 1)
        public int StorageQuantity { get; set; } = 1; // Luôn = 1 cho SSD Boot
        public Product? STORAGE2 { get; set; } // Ổ lưu trữ phụ mở rộng
        public int Storage2Quantity { get; set; } = 1; // Cho phép chọn 1, 2, 3, 4
        public Product? PSU { get; set; }
        public Product? CASE { get; set; }
    }

    public class CompatibilityResult
    {
        public bool IsCompatible { get; set; }
        public string Status { get; set; } = "VALID";
        public int TotalTdpWatt { get; set; } = 35;
        public int RecommendedPsuWatt { get; set; } = 450;
        public List<string> Errors { get; set; } = new();
        public List<string> Warnings { get; set; } = new();
        public List<string> PassedRules { get; set; } = new();
    }

    public class FilterPartsRequest
    {
        public string Category { get; set; } = string.Empty;
        public BuildPartsSelection? CurrentParts { get; set; }
    }

    public class CreateOrderRequest
    {
        public string CustomerName { get; set; } = string.Empty;
        public string Phone { get; set; } = string.Empty;
        public string Address { get; set; } = string.Empty;
        public bool IsCustomBuild { get; set; } = true;
        public decimal TotalAmount { get; set; }
        public List<OrderItem> Items { get; set; } = new();
    }

    public class SaveProductRequest
    {
        public bool IsEdit { get; set; }
        public string Id { get; set; } = string.Empty;
        public string Category { get; set; } = "CPU";
        public string Name { get; set; } = string.Empty;
        public decimal Price { get; set; }
        public int StockQuantity { get; set; } = 10;
        public string ImageUrl { get; set; } = string.Empty;

        // Core Hardware Specs
        public string? Socket { get; set; }
        public int Cores { get; set; }
        public int Threads { get; set; }
        public string? RamType { get; set; }
        public int RamSlots { get; set; }
        public string? FormFactor { get; set; }
        public int CapacityGb { get; set; }
        public int SpeedMhz { get; set; }
        public int VramGb { get; set; }
        public int LengthMm { get; set; }
        public int MaxGpuLengthMm { get; set; }
        public string? SupportedMotherboardsText { get; set; }
        public int TdpWatt { get; set; }
        public int Wattage { get; set; }
        public string? Efficiency { get; set; }
        public bool HasIntegratedGpu { get; set; }
        public string? Capacity { get; set; }
        public string? ReadSpeed { get; set; }
    }

    public class RestockRequest
    {
        public string ProductId { get; set; } = string.Empty;
        public int Quantity { get; set; }
        public string? SerialNumbersText { get; set; }
    }

    public class UpdateOrderStatusRequest
    {
        public string OrderId { get; set; } = string.Empty;
        public string TargetStatus { get; set; } = string.Empty;
        public string? Technician { get; set; }
        public string? TestNotes { get; set; }
    }

    public class AssignSerialRequest
    {
        public string OrderId { get; set; } = string.Empty;
        public string ProductId { get; set; } = string.Empty;
        public string SerialNumber { get; set; } = string.Empty;
    }
}
