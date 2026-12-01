using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.AspNetCore.Mvc;
using PCZoneMVC.Models;
using PCZoneMVC.Services;
using PCZoneMVC.Services.Patterns;

namespace PCZoneMVC.Controllers
{
    public class AdminController : Controller
    {
        private readonly IDataStore _dataStore;
        private readonly IOrderFulfillmentFacade _fulfillmentFacade;

        public AdminController(
            IDataStore dataStore,
            IOrderFulfillmentFacade fulfillmentFacade)
        {
            _dataStore = dataStore;
            _fulfillmentFacade = fulfillmentFacade;
        }

        public IActionResult Index()
        {
            var orders = _dataStore.GetOrders();
            var products = _dataStore.GetProducts();
            var serials = _dataStore.GetSerialInventory();

            ViewBag.TotalOrders = orders.Count;
            ViewBag.AssemblingOrders = orders.Count(o => o.Status == OrderStatus.ASSEMBLING_AND_TESTING);
            ViewBag.PendingOrders = orders.Count(o => o.Status == OrderStatus.PENDING);
            ViewBag.TotalStock = products.Sum(p => p.StockQuantity);
            ViewBag.TotalProducts = products.Count;
            ViewBag.AvailableSerialsCount = serials.Count(s => s.Status == "AVAILABLE");

            return View(orders);
        }

        // Module HĐ (Admin): Quản lý danh sách Hóa đơn / Đơn hàng
        public IActionResult Orders(string? status)
        {
            var orders = _dataStore.GetOrders();
            if (!string.IsNullOrWhiteSpace(status))
            {
                orders = orders.Where(o => o.Status.Equals(status, StringComparison.OrdinalIgnoreCase)).ToList();
            }
            ViewBag.CurrentFilter = status ?? "ALL";
            return View(orders);
        }

        public IActionResult ProcessOrder(string id)
        {
            var order = _dataStore.GetOrderById(id);
            if (order == null) return NotFound();

            var availableSerialsMap = new Dictionary<string, List<string>>();
            foreach (var item in order.Items)
            {
                var avail = _dataStore.GetAvailableSerialsByProduct(item.ProductId).Select(s => s.SerialNumber).ToList();
                availableSerialsMap[item.ProductId] = avail;
            }
            ViewBag.AvailableSerialsMap = availableSerialsMap;

            return View(order);
        }

        // Module SP (Admin): Quản lý danh mục Sản phẩm & Kho Serial
        public IActionResult Inventory(string? category, string? search)
        {
            var products = string.IsNullOrWhiteSpace(category)
                ? _dataStore.GetProducts()
                : _dataStore.GetProductsByCategory(category);

            if (!string.IsNullOrWhiteSpace(search))
            {
                string kw = search.Trim();
                products = products.Where(p =>
                    p.Name.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
                    p.Id.Contains(kw, StringComparison.OrdinalIgnoreCase)).ToList();
            }

            ViewBag.CurrentCategory = category ?? "ALL";
            ViewBag.SearchKeyword = search ?? "";
            ViewBag.AllSerials = _dataStore.GetSerialInventory();

            return View(products);
        }

        // POST: /Admin/SaveProduct (Module SP - Thêm mới / Cập nhật Sản phẩm)
        [HttpPost]
        public IActionResult SaveProduct([FromBody] SaveProductRequest request)
        {
            var (success, message, product) = _fulfillmentFacade.SaveProductCatalog(request);
            if (!success)
            {
                return BadRequest(new { detail = message });
            }
            return Json(new { success = true, message, product });
        }

        // POST: /Admin/DeleteProduct?id=cpu-xxx (Module SP - Xóa Sản phẩm có kiểm tra khóa ngoại HĐ)
        [HttpPost]
        public IActionResult DeleteProduct(string id)
        {
            var (success, message) = _fulfillmentFacade.DeleteProductCatalog(id);
            if (!success)
            {
                return BadRequest(new { detail = message });
            }
            return Json(new { success = true, message });
        }

        [HttpGet]
        public IActionResult GenerateSerials(string productId, int quantity = 5)
        {
            var generated = _fulfillmentFacade.AutoGenerateSerials(productId, quantity);
            return Json(new { success = true, serials = generated });
        }

        [HttpPost]
        public IActionResult Restock([FromBody] RestockRequest request)
        {
            var (success, message, _) = _fulfillmentFacade.RestockInventory(request);
            if (!success)
            {
                return BadRequest(new { detail = message });
            }

            return Json(new { success = true, message });
        }

        [HttpPost]
        public IActionResult UpdateOrderStatus([FromBody] UpdateOrderStatusRequest request)
        {
            var (success, message, order, statusLabel) = _fulfillmentFacade.TransitionOrderState(request);
            if (!success || order == null)
            {
                return BadRequest(new { detail = message });
            }

            return Json(new { success = true, order, statusLabel });
        }

        [HttpPost]
        public IActionResult AssignSerial([FromBody] AssignSerialRequest request)
        {
            var (success, message, order) = _fulfillmentFacade.BindSerialToOrderItem(request);
            if (!success || order == null)
            {
                return BadRequest(new { detail = message });
            }

            return Json(new { success = true, message, order });
        }
    }
}
