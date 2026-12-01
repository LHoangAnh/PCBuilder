using System;
using System.Linq;
using Microsoft.AspNetCore.Mvc;
using PCZoneMVC.Services;

namespace PCZoneMVC.Controllers
{
    public class ProductsController : Controller
    {
        private readonly IDataStore _dataStore;

        public ProductsController(IDataStore dataStore)
        {
            _dataStore = dataStore;
        }

        // GET: /Products?category=CPU&search=... (Module SP - Khách hàng)
        public IActionResult Index(string? category, string? search)
        {
            var products = string.IsNullOrWhiteSpace(category)
                ? _dataStore.GetProducts()
                : _dataStore.GetProductsByCategory(category);

            if (!string.IsNullOrWhiteSpace(search))
            {
                string kw = search.Trim();
                products = products.Where(p =>
                    p.Name.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
                    p.Id.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
                    (p.Specs.Socket != null && p.Specs.Socket.Contains(kw, StringComparison.OrdinalIgnoreCase))).ToList();
            }

            ViewBag.CurrentCategory = category ?? "ALL";
            ViewBag.SearchKeyword = search ?? "";
            return View(products);
        }

        public IActionResult Details(string id)
        {
            var product = _dataStore.GetProductById(id);
            if (product == null) return NotFound();
            return View(product);
        }
    }
}
