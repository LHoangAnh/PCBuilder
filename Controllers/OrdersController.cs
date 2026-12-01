using System;
using System.Linq;
using Microsoft.AspNetCore.Mvc;
using PCZoneMVC.Services;

namespace PCZoneMVC.Controllers
{
    public class OrdersController : Controller
    {
        private readonly IDataStore _dataStore;

        public OrdersController(IDataStore dataStore)
        {
            _dataStore = dataStore;
        }

        // GET: /Orders/ (Module HĐ - Tra cứu Hóa đơn / Đơn hàng)
        public IActionResult Index(string? search)
        {
            var orders = _dataStore.GetOrders();

            if (!string.IsNullOrWhiteSpace(search))
            {
                var clean = search.Trim();
                orders = orders.Where(o =>
                    o.OrderId.Contains(clean, StringComparison.OrdinalIgnoreCase) ||
                    (o.InvoiceNumber != null && o.InvoiceNumber.Contains(clean, StringComparison.OrdinalIgnoreCase)) ||
                    o.Phone.Contains(clean, StringComparison.OrdinalIgnoreCase) ||
                    o.CustomerName.Contains(clean, StringComparison.OrdinalIgnoreCase)).ToList();
            }

            ViewBag.SearchKeyword = search ?? "";
            return View(orders);
        }

        // GET: /Orders/Details/ORD-2026-001
        public IActionResult Details(string id)
        {
            var order = _dataStore.GetOrderById(id);
            if (order == null) return NotFound();
            return View(order);
        }

        // GET: /Orders/Invoice/ORD-2026-001 (Module HĐ - Xuất / In Phiếu Hóa Đơn Bán Hàng & Bảo Hành)
        public IActionResult Invoice(string id)
        {
            var order = _dataStore.GetOrderById(id);
            if (order == null) return NotFound();
            return View(order);
        }
    }
}
