using System;
using System.Collections.Generic;
using System.Linq;
using PCZoneMVC.Models;

namespace PCZoneMVC.Services.Patterns
{
    /// <summary>
    /// [DESIGN PATTERN: Facade Pattern - Mặt tiền điều phối hợp nhất cho Module SP (Sản phẩm) & Module HĐ (Hóa đơn / KCS / Kho)]
    /// </summary>
    public interface IOrderFulfillmentFacade
    {
        (bool Success, string Message, Product? Product) SaveProductCatalog(SaveProductRequest request);
        (bool Success, string Message) DeleteProductCatalog(string productId);
        (bool Success, string Message, Order? Order) PlaceCustomBuildOrder(CreateOrderRequest request);
        (bool Success, string Message, Order? Order, string StatusLabel) TransitionOrderState(UpdateOrderStatusRequest request);
        (bool Success, string Message, Order? Order) BindSerialToOrderItem(AssignSerialRequest request);
        (bool Success, string Message, int CurrentStock) RestockInventory(RestockRequest request);
        List<string> AutoGenerateSerials(string productId, int quantity);
    }

    public class OrderFulfillmentFacade : IOrderFulfillmentFacade
    {
        private readonly IDataStore _dataStore;
        private readonly IPcOrderBuilder _orderBuilder;
        private readonly IOrderStateMachine _stateMachine;
        private readonly ISerialGeneratorFactory _serialFactory;
        private readonly IOrderEventPublisher _eventPublisher;

        public OrderFulfillmentFacade(
            IDataStore dataStore,
            IPcOrderBuilder orderBuilder,
            IOrderStateMachine stateMachine,
            ISerialGeneratorFactory serialFactory,
            IOrderEventPublisher eventPublisher)
        {
            _dataStore = dataStore;
            _orderBuilder = orderBuilder;
            _stateMachine = stateMachine;
            _serialFactory = serialFactory;
            _eventPublisher = eventPublisher;
        }

        public (bool Success, string Message, Product? Product) SaveProductCatalog(SaveProductRequest request)
        {
            if (request == null || string.IsNullOrWhiteSpace(request.Name))
                return (false, "Vui lòng nhập đầy đủ tên sản phẩm linh kiện.", null);

            string prodId = string.IsNullOrWhiteSpace(request.Id)
                ? $"{request.Category.ToLowerInvariant()}-{Guid.NewGuid().ToString("N")[..5]}"
                : request.Id.Trim();

            string img = string.IsNullOrWhiteSpace(request.ImageUrl)
                ? "https://images.unsplash.com/photo-1591799264318-7e6ef8ddb7ea?w=500&auto=format&fit=crop"
                : request.ImageUrl.Trim();

            var supportedMbs = new List<string>();
            if (!string.IsNullOrWhiteSpace(request.SupportedMotherboardsText))
            {
                supportedMbs = request.SupportedMotherboardsText
                    .Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(s => s.Trim())
                    .Where(s => !string.IsNullOrWhiteSpace(s))
                    .ToList();
            }

            var product = new Product
            {
                Id = prodId,
                Category = (request.Category ?? "CPU").Trim().ToUpperInvariant(),
                Name = request.Name.Trim(),
                Price = request.Price,
                StockQuantity = request.StockQuantity,
                ImageUrl = img,
                Specs = new HardwareSpecs
                {
                    Socket = string.IsNullOrWhiteSpace(request.Socket) ? null : request.Socket.Trim(),
                    Cores = request.Cores,
                    Threads = request.Threads,
                    RamType = string.IsNullOrWhiteSpace(request.RamType) ? null : request.RamType.Trim().ToUpperInvariant(),
                    RamSlots = request.RamSlots,
                    FormFactor = string.IsNullOrWhiteSpace(request.FormFactor) ? null : request.FormFactor.Trim(),
                    CapacityGb = request.CapacityGb,
                    SpeedMhz = request.SpeedMhz,
                    VramGb = request.VramGb,
                    LengthMm = request.LengthMm,
                    MaxGpuLengthMm = request.MaxGpuLengthMm,
                    SupportedMotherboards = supportedMbs,
                    TdpWatt = request.TdpWatt,
                    Wattage = request.Wattage,
                    Efficiency = string.IsNullOrWhiteSpace(request.Efficiency) ? "80 Plus Bronze" : request.Efficiency.Trim(),
                    HasIntegratedGpu = request.HasIntegratedGpu,
                    Capacity = string.IsNullOrWhiteSpace(request.Capacity) ? null : request.Capacity.Trim(),
                    ReadSpeed = string.IsNullOrWhiteSpace(request.ReadSpeed) ? null : request.ReadSpeed.Trim()
                }
            };

            var (ok, msg) = _dataStore.SaveProduct(product, request.IsEdit);
            return (ok, msg, ok ? product : null);
        }

        public (bool Success, string Message) DeleteProductCatalog(string productId)
        {
            if (string.IsNullOrWhiteSpace(productId))
                return (false, "Mã sản phẩm không hợp lệ.");
            return _dataStore.DeleteProduct(productId.Trim());
        }

        public (bool Success, string Message, Order? Order) PlaceCustomBuildOrder(CreateOrderRequest request)
        {
            if (request == null || string.IsNullOrWhiteSpace(request.CustomerName) || string.IsNullOrWhiteSpace(request.Phone))
            {
                return (false, "Vui lòng nhập họ tên và số điện thoại người nhận.", null);
            }

            if (request.Items == null || request.Items.Count == 0)
            {
                return (false, "Hóa đơn phải có ít nhất 1 sản phẩm linh kiện.", null);
            }

            var director = new PcOrderDirector(_orderBuilder);
            var order = director.ConstructFromRequest(request);

            _eventPublisher.NotifyOrderCreated(order);
            _dataStore.AddOrder(order);

            return (true, "Lập hóa đơn đặt hàng thành công!", order);
        }

        public (bool Success, string Message, Order? Order, string StatusLabel) TransitionOrderState(UpdateOrderStatusRequest request)
        {
            var order = _dataStore.GetOrderById(request.OrderId);
            if (order == null)
                return (false, "Không tìm thấy hóa đơn / đơn hàng.", null, string.Empty);

            string prevStatus = order.Status;

            var (isAllowed, reason) = _stateMachine.CanTransition(order.Status, request.TargetStatus);
            if (!isAllowed)
                return (false, reason, null, string.Empty);

            if (!string.IsNullOrWhiteSpace(request.TestNotes)) order.TestNotes = request.TestNotes;
            if (!string.IsNullOrWhiteSpace(request.Technician)) order.Technician = request.Technician;

            if (request.TargetStatus == OrderStatus.QC_PASSED)
            {
                var (isValid, qcReason) = _stateMachine.ValidateQcRequirements(order);
                if (!isValid)
                    return (false, qcReason, null, string.Empty);
            }

            order.Status = request.TargetStatus;

            _eventPublisher.NotifyOrderStatusChanged(order, prevStatus, order.Status);
            _dataStore.UpdateOrder(order);

            return (true, "Cập nhật trạng thái thành công.", order, OrderStatus.GetLabel(order.Status));
        }

        public (bool Success, string Message, Order? Order) BindSerialToOrderItem(AssignSerialRequest request)
        {
            var order = _dataStore.GetOrderById(request.OrderId);
            if (order == null)
                return (false, "Không tìm thấy hóa đơn / đơn hàng.", null);

            var item = order.Items.FirstOrDefault(i => i.ProductId.Equals(request.ProductId, StringComparison.OrdinalIgnoreCase) && string.IsNullOrWhiteSpace(i.Serial))
                       ?? order.Items.FirstOrDefault(i => i.ProductId.Equals(request.ProductId, StringComparison.OrdinalIgnoreCase));

            if (item == null)
                return (false, "Không tìm thấy linh kiện trong hóa đơn này.", null);

            string cleanSerial = (request.SerialNumber ?? string.Empty).Trim().ToUpperInvariant();
            if (string.IsNullOrWhiteSpace(cleanSerial))
                return (false, "Mã Serial không được để trống.", null);

            // Kiểm tra Unique Serial trên các hóa đơn khác (Ràng buộc UX_OrderItems_Serial_NotNull)
            bool duplicateUsed = _dataStore.GetOrders().Any(o =>
                !o.OrderId.Equals(order.OrderId, StringComparison.OrdinalIgnoreCase) &&
                o.Items.Any(it => cleanSerial.Equals(it.Serial, StringComparison.OrdinalIgnoreCase)));
            if (duplicateUsed)
                return (false, $"Vi phạm khóa duy nhất (UX_OrderItems_Serial): Mã Serial [{cleanSerial}] đã được xuất cho hóa đơn khác!", null);

            item.Serial = cleanSerial;

            var existingSerial = _dataStore.GetSerial(cleanSerial);
            if (existingSerial != null && existingSerial.Status == "AVAILABLE")
            {
                existingSerial.Status = "RESERVED";
                existingSerial.OrderId = order.OrderId;
                _dataStore.AddOrUpdateSerial(existingSerial);
            }

            _dataStore.UpdateOrder(order);
            return (true, "Đã lưu mã Serial thành công!", order);
        }

        public (bool Success, string Message, int CurrentStock) RestockInventory(RestockRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.ProductId) || request.Quantity <= 0)
            {
                return (false, "Vui lòng chọn linh kiện và nhập số lượng nhập hàng hợp lệ.", 0);
            }

            var product = _dataStore.GetProductById(request.ProductId);
            if (product == null)
                return (false, "Không tìm thấy linh kiện.", 0);

            var serialList = new List<string>();
            if (!string.IsNullOrWhiteSpace(request.SerialNumbersText))
            {
                serialList = request.SerialNumbersText
                    .Split(new[] { ',', '\n', '\r', ';' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(s => s.Trim().ToUpperInvariant())
                    .Where(s => !string.IsNullOrWhiteSpace(s))
                    .ToList();
            }

            if (serialList.Count == 0)
            {
                serialList = AutoGenerateSerials(product.Id, request.Quantity);
            }

            _dataStore.RestockProduct(request.ProductId, request.Quantity, serialList);
            return (true, $"Nhập kho thành công {request.Quantity} {product.Name}! Tồn kho hiện tại: {product.StockQuantity}.", product.StockQuantity);
        }

        public List<string> AutoGenerateSerials(string productId, int quantity)
        {
            var product = _dataStore.GetProductById(productId);
            string key = product != null ? $"{product.Id} {product.Name}" : productId;
            var generator = _serialFactory.CreateGenerator(key);
            return generator.GenerateBatch(quantity);
        }
    }
}
