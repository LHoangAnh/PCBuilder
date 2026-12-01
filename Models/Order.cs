using System;
using System.Collections.Generic;

namespace PCZoneMVC.Models
{
    public static class OrderStatus
    {
        public const string PENDING = "PENDING";
        public const string CONFIRMED = "CONFIRMED";
        public const string ASSEMBLING_AND_TESTING = "ASSEMBLING_AND_TESTING";
        public const string QC_PASSED = "QC_PASSED";
        public const string PACKAGING = "PACKAGING";
        public const string SHIPPING = "SHIPPING";
        public const string DELIVERED = "DELIVERED";
        public const string RMA_PROCESSING = "RMA_PROCESSING";
        public const string CANCELLED = "CANCELLED";

        public static string GetLabel(string status)
        {
            return status switch
            {
                PENDING => "Chờ xác nhận",
                CONFIRMED => "Đã xác nhận",
                ASSEMBLING_AND_TESTING => "Đang lắp ráp & Stress-test",
                QC_PASSED => "KCS Đạt chuẩn (Đã gắn Serial)",
                PACKAGING => "Đang đóng gói niêm phong",
                SHIPPING => "Đang giao hàng",
                DELIVERED => "Giao thành công (Kích hoạt BH)",
                RMA_PROCESSING => "Đổi trả / Bảo hành linh kiện",
                CANCELLED => "Đã hủy đơn",
                _ => status
            };
        }
    }

    public class OrderItem
    {
        public string ProductId { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public decimal Price { get; set; }
        public string Serial { get; set; } = string.Empty; // Bound during assembly/QC
    }

    public class Order
    {
        public string OrderId { get; set; } = string.Empty;
        public string InvoiceNumber { get; set; } = string.Empty;
        public string CustomerName { get; set; } = string.Empty;
        public string Phone { get; set; } = string.Empty;
        public string Address { get; set; } = string.Empty;
        public string Status { get; set; } = OrderStatus.PENDING;
        public string CreatedAt { get; set; } = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
        public bool IsCustomBuild { get; set; } = true;
        public decimal TotalAmount { get; set; }
        public string? TestNotes { get; set; }
        public string? Technician { get; set; }
        public List<OrderItem> Items { get; set; } = new();
    }

    public class RmaRecord
    {
        public string Date { get; set; } = string.Empty;
        public string Issue { get; set; } = string.Empty;
        public string Action { get; set; } = string.Empty;
        public string Status { get; set; } = "RESOLVED";
    }

    public class SerialItem
    {
        public string SerialNumber { get; set; } = string.Empty;
        public string ProductId { get; set; } = string.Empty;
        public string ProductName { get; set; } = string.Empty;
        public string Status { get; set; } = "AVAILABLE"; // AVAILABLE, RESERVED, SOLD
        public string? OrderId { get; set; }
        public int WarrantyMonths { get; set; } = 36;
        public string? ActivationDate { get; set; }
        public string? ExpiryDate { get; set; }
        public string? CustomerName { get; set; }
        public string? CustomerPhone { get; set; }
        public List<RmaRecord> RmaHistory { get; set; } = new();
    }
}
