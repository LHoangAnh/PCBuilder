using System;
using System.Collections.Generic;
using System.Linq;
using PCZoneMVC.Models;

namespace PCZoneMVC.Services.Patterns
{
    /// <summary>
    /// [DESIGN PATTERN: Builder Pattern - Giao diện khởi tạo đơn hàng cấu hình PC từng bước]
    /// </summary>
    public interface IPcOrderBuilder
    {
        IPcOrderBuilder Reset();
        IPcOrderBuilder WithCustomer(string customerName, string phone, string address);
        IPcOrderBuilder WithBuildMode(bool isCustomBuild);
        IPcOrderBuilder AddItems(IEnumerable<OrderItem> items);
        IPcOrderBuilder WithTechnicianDefault(string defaultTechnician);
        Order Build();
    }

    public class CustomPcOrderBuilder : IPcOrderBuilder
    {
        private Order _order = new();

        public CustomPcOrderBuilder()
        {
            Reset();
        }

        public IPcOrderBuilder Reset()
        {
            string suffix = Guid.NewGuid().ToString("N")[..6].ToUpper();
            _order = new Order
            {
                OrderId = $"ORD-{DateTime.Now:yyyy}-{suffix}",
                InvoiceNumber = $"HD-{DateTime.Now:yyyy}-{suffix}",
                CreatedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm"),
                Status = OrderStatus.PENDING,
                Technician = "Chưa chỉ định",
                TestNotes = string.Empty,
                Items = new List<OrderItem>()
            };
            return this;
        }

        public IPcOrderBuilder WithCustomer(string customerName, string phone, string address)
        {
            _order.CustomerName = customerName?.Trim() ?? string.Empty;
            _order.Phone = phone?.Trim() ?? string.Empty;
            _order.Address = address?.Trim() ?? string.Empty;
            return this;
        }

        public IPcOrderBuilder WithBuildMode(bool isCustomBuild)
        {
            _order.IsCustomBuild = isCustomBuild;
            return this;
        }

        public IPcOrderBuilder AddItems(IEnumerable<OrderItem> items)
        {
            if (items != null)
            {
                foreach (var item in items)
                {
                    _order.Items.Add(new OrderItem
                    {
                        ProductId = item.ProductId,
                        Name = item.Name,
                        Price = item.Price,
                        Serial = string.Empty // Chờ KTV quét xuất kho khi lắp ráp
                    });
                }
            }
            return this;
        }

        public IPcOrderBuilder WithTechnicianDefault(string defaultTechnician)
        {
            _order.Technician = defaultTechnician;
            return this;
        }

        public Order Build()
        {
            _order.TotalAmount = _order.Items.Sum(i => i.Price);
            var builtOrder = _order;
            Reset();
            return builtOrder;
        }
    }

    /// <summary>
    /// [DESIGN PATTERN: Builder Pattern - Director điều phối quy trình dựng đơn chuẩn]
    /// </summary>
    public class PcOrderDirector
    {
        private readonly IPcOrderBuilder _builder;

        public PcOrderDirector(IPcOrderBuilder builder)
        {
            _builder = builder;
        }

        public Order ConstructFromRequest(CreateOrderRequest request)
        {
            return _builder
                .Reset()
                .WithCustomer(request.CustomerName, request.Phone, request.Address)
                .WithBuildMode(request.IsCustomBuild)
                .WithTechnicianDefault("Chưa chỉ định")
                .AddItems(request.Items)
                .Build();
        }
    }
}
