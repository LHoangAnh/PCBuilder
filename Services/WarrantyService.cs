using System;
using System.Collections.Generic;
using System.Linq;
using PCZoneMVC.Models;

namespace PCZoneMVC.Services
{
    public class WarrantyLookupResult
    {
        public bool Found { get; set; }
        public string Message { get; set; } = string.Empty;
        public string SerialNumber { get; set; } = string.Empty;
        public string ProductId { get; set; } = string.Empty;
        public string ProductName { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public string? OrderId { get; set; }
        public string? CustomerName { get; set; }
        public string? CustomerPhone { get; set; }
        public int WarrantyMonths { get; set; } = 36;
        public string? ActivationDate { get; set; }
        public string? ExpiryDate { get; set; }
        public bool IsExpired { get; set; }
        public int RemainingDays { get; set; }
        public List<RmaRecord> RmaHistory { get; set; } = new();
    }

    public interface IWarrantyService
    {
        WarrantyLookupResult LookupBySerial(string serialNumber);
        void ActivateOrderSerials(Order order);
    }

    public class WarrantyService : IWarrantyService
    {
        private readonly IDataStore _dataStore;

        public WarrantyService(IDataStore dataStore)
        {
            _dataStore = dataStore;
        }

        public WarrantyLookupResult LookupBySerial(string serialNumber)
        {
            if (string.IsNullOrWhiteSpace(serialNumber))
            {
                return new WarrantyLookupResult { Found = false, Message = "Vui lòng nhập mã Serial hợp lệ." };
            }

            var item = _dataStore.GetSerial(serialNumber.Trim());
            if (item == null)
            {
                return new WarrantyLookupResult { Found = false, Message = $"Không tìm thấy thông tin bảo hành cho mã Serial [{serialNumber}]." };
            }

            bool isExpired = false;
            int remainingDays = 0;

            if (!string.IsNullOrWhiteSpace(item.ExpiryDate) && DateTime.TryParse(item.ExpiryDate, out var exp))
            {
                var delta = (exp - DateTime.Now).Days;
                if (delta < 0)
                {
                    isExpired = true;
                    remainingDays = 0;
                }
                else
                {
                    remainingDays = delta;
                }
            }

            return new WarrantyLookupResult
            {
                Found = true,
                SerialNumber = item.SerialNumber,
                ProductId = item.ProductId,
                ProductName = item.ProductName,
                Status = item.Status,
                OrderId = item.OrderId,
                CustomerName = item.CustomerName,
                CustomerPhone = item.CustomerPhone,
                WarrantyMonths = item.WarrantyMonths,
                ActivationDate = item.ActivationDate,
                ExpiryDate = item.ExpiryDate,
                IsExpired = isExpired,
                RemainingDays = remainingDays,
                RmaHistory = item.RmaHistory
            };
        }

        public void ActivateOrderSerials(Order order)
        {
            var now = DateTime.Now;
            var actDate = now.ToString("yyyy-MM-dd");

            foreach (var item in order.Items)
            {
                if (string.IsNullOrWhiteSpace(item.Serial)) continue;

                var existing = _dataStore.GetSerial(item.Serial);
                if (existing != null)
                {
                    existing.Status = "SOLD";
                    existing.OrderId = order.OrderId;
                    existing.CustomerName = order.CustomerName;
                    existing.CustomerPhone = order.Phone;
                    existing.ActivationDate = actDate;
                    existing.ExpiryDate = now.AddDays(existing.WarrantyMonths * 30.5).ToString("yyyy-MM-dd");
                    _dataStore.AddOrUpdateSerial(existing);
                }
                else
                {
                    var newSerial = new SerialItem
                    {
                        SerialNumber = item.Serial.ToUpper(),
                        ProductId = item.ProductId,
                        ProductName = item.Name,
                        Status = "SOLD",
                        OrderId = order.OrderId,
                        WarrantyMonths = 36,
                        ActivationDate = actDate,
                        ExpiryDate = now.AddDays(36 * 30.5).ToString("yyyy-MM-dd"),
                        CustomerName = order.CustomerName,
                        CustomerPhone = order.Phone
                    };
                    _dataStore.AddOrUpdateSerial(newSerial);
                }
            }
        }
    }
}
