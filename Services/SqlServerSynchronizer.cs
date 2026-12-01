using System;
using System.Collections.Generic;
using Microsoft.Data.SqlClient;
using PCZoneMVC.Models;

namespace PCZoneMVC.Services
{
    /// <summary>
    /// Đồng bộ thời gian thực dữ liệu Sản phẩm (SP), Hóa đơn (HĐ) và Serial với CSDL vật lý SQL Server (PCZoneDB).
    /// Tự động fallback an toàn nếu máy chạy chưa bật dịch vụ SQL Server.
    /// </summary>
    public static class SqlServerSynchronizer
    {
        private const string DefaultConnStr = "Server=.\\SQLEXPRESS;Database=PCZoneDB;Trusted_Connection=True;TrustServerCertificate=True;Connection Timeout=2;";

        public static void UpsertProduct(Product p)
        {
            try
            {
                using var conn = new SqlConnection(DefaultConnStr);
                conn.Open();

                string sku = "SKU-" + p.Id.ToUpperInvariant();
                const string sqlProd = @"
IF EXISTS (SELECT 1 FROM Products WHERE ProductId = @Id)
BEGIN
    UPDATE Products
    SET CategoryCode = @Cat, ProductName = @Name, Price = @Price, StockQuantity = @Stock, ImageUrl = @Img
    WHERE ProductId = @Id;
END
ELSE
BEGIN
    INSERT INTO Products (ProductId, SkuCode, CategoryCode, ProductName, Price, StockQuantity, ImageUrl, IsActive)
    VALUES (@Id, @Sku, @Cat, @Name, @Price, @Stock, @Img, 1);
END";
                using (var cmd = new SqlCommand(sqlProd, conn))
                {
                    cmd.Parameters.AddWithValue("@Id", p.Id);
                    cmd.Parameters.AddWithValue("@Sku", sku);
                    cmd.Parameters.AddWithValue("@Cat", p.Category);
                    cmd.Parameters.AddWithValue("@Name", p.Name);
                    cmd.Parameters.AddWithValue("@Price", p.Price);
                    cmd.Parameters.AddWithValue("@Stock", Math.Max(0, p.StockQuantity));
                    cmd.Parameters.AddWithValue("@Img", (object?)p.ImageUrl ?? DBNull.Value);
                    cmd.ExecuteNonQuery();
                }

                var s = p.Specs ?? new HardwareSpecs();
                string? ramType = string.IsNullOrWhiteSpace(s.RamType) ? null : s.RamType.ToUpperInvariant();
                if (ramType != "DDR4" && ramType != "DDR5") ramType = null;
                string? supMb = s.SupportedMotherboards != null && s.SupportedMotherboards.Count > 0
                    ? string.Join(",", s.SupportedMotherboards)
                    : null;

                const string sqlSpecs = @"
IF EXISTS (SELECT 1 FROM HardwareSpecs WHERE ProductId = @Id)
BEGIN
    UPDATE HardwareSpecs
    SET Socket=@Socket, Cores=@Cores, Threads=@Threads, RamType=@RamType, RamSlots=@RamSlots,
        FormFactor=@FormFactor, CapacityGb=@CapGb, SpeedMhz=@Speed, VramGb=@Vram,
        LengthMm=@Len, MaxGpuLengthMm=@MaxGpu, SupportedMotherboards=@SupMb,
        TdpWatt=@Tdp, Wattage=@Watt, Efficiency=@Eff, HasIntegratedGpu=@Igpu,
        Capacity=@Cap, ReadSpeed=@Read
    WHERE ProductId = @Id;
END
ELSE
BEGIN
    INSERT INTO HardwareSpecs (ProductId, Socket, Cores, Threads, RamType, RamSlots, FormFactor, CapacityGb, SpeedMhz, VramGb, LengthMm, MaxGpuLengthMm, SupportedMotherboards, TdpWatt, Wattage, Efficiency, HasIntegratedGpu, Capacity, ReadSpeed)
    VALUES (@Id, @Socket, @Cores, @Threads, @RamType, @RamSlots, @FormFactor, @CapGb, @Speed, @Vram, @Len, @MaxGpu, @SupMb, @Tdp, @Watt, @Eff, @Igpu, @Cap, @Read);
END";
                using (var cmd2 = new SqlCommand(sqlSpecs, conn))
                {
                    cmd2.Parameters.AddWithValue("@Id", p.Id);
                    cmd2.Parameters.AddWithValue("@Socket", (object?)s.Socket ?? DBNull.Value);
                    cmd2.Parameters.AddWithValue("@Cores", Math.Max(0, s.Cores));
                    cmd2.Parameters.AddWithValue("@Threads", Math.Max(0, s.Threads));
                    cmd2.Parameters.AddWithValue("@RamType", (object?)ramType ?? DBNull.Value);
                    cmd2.Parameters.AddWithValue("@RamSlots", Math.Clamp(s.RamSlots, 0, 8));
                    cmd2.Parameters.AddWithValue("@FormFactor", (object?)s.FormFactor ?? DBNull.Value);
                    cmd2.Parameters.AddWithValue("@CapGb", Math.Max(0, s.CapacityGb));
                    cmd2.Parameters.AddWithValue("@Speed", Math.Max(0, s.SpeedMhz));
                    cmd2.Parameters.AddWithValue("@Vram", Math.Max(0, s.VramGb));
                    cmd2.Parameters.AddWithValue("@Len", Math.Max(0, s.LengthMm));
                    cmd2.Parameters.AddWithValue("@MaxGpu", Math.Max(0, s.MaxGpuLengthMm));
                    cmd2.Parameters.AddWithValue("@SupMb", (object?)supMb ?? DBNull.Value);
                    cmd2.Parameters.AddWithValue("@Tdp", Math.Max(0, s.TdpWatt));
                    cmd2.Parameters.AddWithValue("@Watt", Math.Max(0, s.Wattage));
                    cmd2.Parameters.AddWithValue("@Eff", (object?)s.Efficiency ?? DBNull.Value);
                    cmd2.Parameters.AddWithValue("@Igpu", s.HasIntegratedGpu);
                    cmd2.Parameters.AddWithValue("@Cap", (object?)s.Capacity ?? DBNull.Value);
                    cmd2.Parameters.AddWithValue("@Read", (object?)s.ReadSpeed ?? DBNull.Value);
                    cmd2.ExecuteNonQuery();
                }
            }
            catch
            {
                // Fallback an toàn nếu SQL Server tắt
            }
        }

        public static void DeleteProduct(string productId)
        {
            try
            {
                using var conn = new SqlConnection(DefaultConnStr);
                conn.Open();
                using var cmd = new SqlCommand("DELETE FROM Products WHERE ProductId = @Id", conn);
                cmd.Parameters.AddWithValue("@Id", productId);
                cmd.ExecuteNonQuery();
            }
            catch { }
        }

        public static void UpsertOrder(Order o, List<Product> allProducts)
        {
            try
            {
                using var conn = new SqlConnection(DefaultConnStr);
                conn.Open();

                // Đảm bảo các Product trong đơn đã có mặt trong SQL Server trước khi chèn khóa ngoại OrderItems
                foreach (var it in o.Items)
                {
                    var p = allProducts.Find(x => x.Id.Equals(it.ProductId, StringComparison.OrdinalIgnoreCase));
                    if (p != null) UpsertProduct(p);
                }

                string inv = string.IsNullOrWhiteSpace(o.InvoiceNumber)
                    ? "HD-" + o.OrderId.Replace("ORD-", "")
                    : o.InvoiceNumber;

                const string sqlOrd = @"
SET QUOTED_IDENTIFIER ON;
IF EXISTS (SELECT 1 FROM Orders WHERE OrderId = @OrderId)
BEGIN
    UPDATE Orders
    SET Status = @Status, Technician = @Tech, TestNotes = @Notes, TotalAmount = @Total
    WHERE OrderId = @OrderId;
END
ELSE
BEGIN
    INSERT INTO Orders (OrderId, InvoiceNumber, CustomerName, Phone, Address, Status, CreatedAt, IsCustomBuild, TotalAmount, Technician, TestNotes)
    VALUES (@OrderId, @Inv, @Cust, @Phone, @Addr, @Status, GETDATE(), @IsCustom, @Total, @Tech, @Notes);
END";
                using (var cmd = new SqlCommand(sqlOrd, conn))
                {
                    cmd.Parameters.AddWithValue("@OrderId", o.OrderId);
                    cmd.Parameters.AddWithValue("@Inv", inv);
                    cmd.Parameters.AddWithValue("@Cust", o.CustomerName);
                    cmd.Parameters.AddWithValue("@Phone", o.Phone.Length >= 9 ? o.Phone : o.Phone.PadRight(10, '0'));
                    cmd.Parameters.AddWithValue("@Addr", string.IsNullOrWhiteSpace(o.Address) ? "Tại cửa hàng" : o.Address);
                    cmd.Parameters.AddWithValue("@Status", o.Status);
                    cmd.Parameters.AddWithValue("@IsCustom", o.IsCustomBuild);
                    cmd.Parameters.AddWithValue("@Total", Math.Max(0, o.TotalAmount));
                    cmd.Parameters.AddWithValue("@Tech", (object?)o.Technician ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@Notes", (object?)o.TestNotes ?? DBNull.Value);
                    cmd.ExecuteNonQuery();
                }

                using (var delCmd = new SqlCommand("SET QUOTED_IDENTIFIER ON; DELETE FROM OrderItems WHERE OrderId = @OrderId;", conn))
                {
                    delCmd.Parameters.AddWithValue("@OrderId", o.OrderId);
                    delCmd.ExecuteNonQuery();
                }

                foreach (var it in o.Items)
                {
                    using var itemCmd = new SqlCommand(@"
SET QUOTED_IDENTIFIER ON;
INSERT INTO OrderItems (OrderId, ProductId, ItemName, UnitPrice, SerialNumber)
VALUES (@OrderId, @ProdId, @Name, @Price, @Serial);", conn);
                    itemCmd.Parameters.AddWithValue("@OrderId", o.OrderId);
                    itemCmd.Parameters.AddWithValue("@ProdId", it.ProductId);
                    itemCmd.Parameters.AddWithValue("@Name", it.Name);
                    itemCmd.Parameters.AddWithValue("@Price", Math.Max(1m, it.Price));
                    itemCmd.Parameters.AddWithValue("@Serial", string.IsNullOrWhiteSpace(it.Serial) ? DBNull.Value : it.Serial);
                    itemCmd.ExecuteNonQuery();
                }
            }
            catch { }
        }

        public static void UpsertSerial(SerialItem s, Product? productIfAny)
        {
            try
            {
                if (productIfAny != null) UpsertProduct(productIfAny);
                using var conn = new SqlConnection(DefaultConnStr);
                conn.Open();
                const string sql = @"
IF EXISTS (SELECT 1 FROM SerialItems WHERE SerialNumber = @Sn)
BEGIN
    UPDATE SerialItems
    SET Status = @Status, OrderId = CASE WHEN EXISTS(SELECT 1 FROM Orders WHERE OrderId = @OrderId) THEN @OrderId ELSE OrderId END,
        ActivationDate = @ActDate, ExpiryDate = @ExpDate, CustomerName = @Cust, CustomerPhone = @Phone
    WHERE SerialNumber = @Sn;
END
ELSE IF EXISTS (SELECT 1 FROM Products WHERE ProductId = @ProdId)
BEGIN
    INSERT INTO SerialItems (SerialNumber, ProductId, ProductName, Status, WarrantyMonths)
    VALUES (@Sn, @ProdId, @ProdName, @Status, @Months);
END";
                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@Sn", s.SerialNumber);
                cmd.Parameters.AddWithValue("@ProdId", s.ProductId);
                cmd.Parameters.AddWithValue("@ProdName", s.ProductName);
                cmd.Parameters.AddWithValue("@Status", s.Status);
                cmd.Parameters.AddWithValue("@OrderId", (object?)s.OrderId ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@Months", Math.Clamp(s.WarrantyMonths, 6, 120));
                cmd.Parameters.AddWithValue("@ActDate", DateTime.TryParse(s.ActivationDate, out var d1) ? d1 : DBNull.Value);
                cmd.Parameters.AddWithValue("@ExpDate", DateTime.TryParse(s.ExpiryDate, out var d2) ? d2 : DBNull.Value);
                cmd.Parameters.AddWithValue("@Cust", (object?)s.CustomerName ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@Phone", (object?)s.CustomerPhone ?? DBNull.Value);
                cmd.ExecuteNonQuery();
            }
            catch { }
        }
    }
}
