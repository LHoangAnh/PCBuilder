using System;
using System.Collections.Generic;
using System.IO;
using PCZoneMVC.Models;

namespace PCZoneMVC.Services.Patterns
{
    /// <summary>
    /// [DESIGN PATTERN: Observer Pattern - Lắng nghe sự kiện thay đổi vòng đời đơn hàng]
    /// </summary>
    public interface IOrderObserver
    {
        void OnOrderCreated(Order order);
        void OnOrderStatusChanged(Order order, string previousStatus, string newStatus);
    }

    public interface IOrderEventPublisher
    {
        void Subscribe(IOrderObserver observer);
        void NotifyOrderCreated(Order order);
        void NotifyOrderStatusChanged(Order order, string previousStatus, string newStatus);
    }

    public class OrderEventPublisher : IOrderEventPublisher
    {
        private readonly List<IOrderObserver> _observers = new();

        public OrderEventPublisher(IEnumerable<IOrderObserver> observers)
        {
            if (observers != null)
            {
                _observers.AddRange(observers);
            }
        }

        public void Subscribe(IOrderObserver observer)
        {
            if (!_observers.Contains(observer))
                _observers.Add(observer);
        }

        public void NotifyOrderCreated(Order order)
        {
            foreach (var observer in _observers)
            {
                observer.OnOrderCreated(order);
            }
        }

        public void NotifyOrderStatusChanged(Order order, string previousStatus, string newStatus)
        {
            foreach (var observer in _observers)
            {
                observer.OnOrderStatusChanged(order, previousStatus, newStatus);
            }
        }
    }

    /// <summary>
    /// Observer 1: Đồng bộ tồn kho & trạng thái giữ chỗ Serial khi tạo đơn hoặc hủy đơn.
    /// </summary>
    public class InventoryReservationObserver : IOrderObserver
    {
        private readonly IDataStore _dataStore;

        public InventoryReservationObserver(IDataStore dataStore)
        {
            _dataStore = dataStore;
        }

        public void OnOrderCreated(Order order)
        {
            foreach (var item in order.Items)
            {
                var prod = _dataStore.GetProductById(item.ProductId);
                if (prod != null && prod.StockQuantity > 0)
                {
                    prod.StockQuantity -= 1;
                }
            }
        }

        public void OnOrderStatusChanged(Order order, string previousStatus, string newStatus)
        {
            if (newStatus == OrderStatus.CANCELLED && previousStatus != OrderStatus.CANCELLED)
            {
                foreach (var item in order.Items)
                {
                    var prod = _dataStore.GetProductById(item.ProductId);
                    if (prod != null) prod.StockQuantity += 1;

                    if (!string.IsNullOrWhiteSpace(item.Serial))
                    {
                        var sn = _dataStore.GetSerial(item.Serial);
                        if (sn != null && sn.Status != "SOLD")
                        {
                            sn.Status = "AVAILABLE";
                            sn.OrderId = null;
                            _dataStore.AddOrUpdateSerial(sn);
                        }
                    }
                }
            }
        }
    }

    /// <summary>
    /// Observer 2: Tự động kích hoạt bảo hành điện tử 36 tháng cho toàn bộ Serial khi đơn chuyển sang DELIVERED.
    /// </summary>
    public class WarrantyActivationObserver : IOrderObserver
    {
        private readonly IWarrantyService _warrantyService;

        public WarrantyActivationObserver(IWarrantyService warrantyService)
        {
            _warrantyService = warrantyService;
        }

        public void OnOrderCreated(Order order) { }

        public void OnOrderStatusChanged(Order order, string previousStatus, string newStatus)
        {
            if (newStatus == OrderStatus.DELIVERED)
            {
                _warrantyService.ActivateOrderSerials(order);
            }
        }
    }

    /// <summary>
    /// Observer 3: Ghi nhật ký kiểm toán (Audit Trail) cho mọi biến động đơn hàng & KCS.
    /// </summary>
    public class AuditLogObserver : IOrderObserver
    {
        private readonly string _logPath;

        public AuditLogObserver()
        {
            var dataDir = Path.Combine(Directory.GetCurrentDirectory(), "Data");
            if (!Directory.Exists(dataDir)) Directory.CreateDirectory(dataDir);
            _logPath = Path.Combine(dataDir, "order_audit_logs.txt");
        }

        public void OnOrderCreated(Order order)
        {
            AppendLog($"[CREATED] Đơn #{order.OrderId} | Khách: {order.CustomerName} | Tổng: {order.TotalAmount:N0}đ");
        }

        public void OnOrderStatusChanged(Order order, string previousStatus, string newStatus)
        {
            AppendLog($"[STATE_CHANGE] Đơn #{order.OrderId}: {previousStatus} -> {newStatus} | KTV: {order.Technician}");
        }

        private void AppendLog(string line)
        {
            try
            {
                File.AppendAllLines(_logPath, new[] { $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {line}" });
            }
            catch { }
        }
    }
}
