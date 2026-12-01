using System;
using Microsoft.AspNetCore.Mvc;
using PCZoneMVC.Models;
using PCZoneMVC.Services;
using PCZoneMVC.Services.Patterns;

namespace PCZoneMVC.Controllers
{
    public class BuilderController : Controller
    {
        private readonly IDataStore _dataStore;
        private readonly ICompatibilityEngine _compatibilityEngine;
        private readonly IOrderFulfillmentFacade _fulfillmentFacade;

        public BuilderController(
            IDataStore dataStore,
            ICompatibilityEngine compatibilityEngine,
            IOrderFulfillmentFacade fulfillmentFacade)
        {
            _dataStore = dataStore;
            _compatibilityEngine = compatibilityEngine;
            _fulfillmentFacade = fulfillmentFacade;
        }

        // GET: /Builder/ or /
        public IActionResult Index(string? addId)
        {
            var allProducts = _dataStore.GetProducts();
            ViewBag.AllProducts = allProducts;
            if (!string.IsNullOrWhiteSpace(addId))
            {
                var itemToAdd = _dataStore.GetProductById(addId.Trim());
                ViewBag.AutoAddProduct = itemToAdd;
            }
            return View();
        }

        // POST: /Builder/ValidateBuild (Chain of Responsibility Engine)
        [HttpPost]
        public IActionResult ValidateBuild([FromBody] BuildPartsSelection? parts)
        {
            var result = _compatibilityEngine.ValidateConfiguration(parts ?? new BuildPartsSelection());
            return Json(result);
        }

        // POST: /Builder/FilterCompatible
        [HttpPost]
        public IActionResult FilterCompatible([FromBody] FilterPartsRequest? request)
        {
            var all = _dataStore.GetProducts();
            if (request == null || string.IsNullOrWhiteSpace(request.Category))
            {
                return Json(all);
            }

            var currentParts = request.CurrentParts ?? new BuildPartsSelection();
            var filtered = _compatibilityEngine.FilterCompatibleItems(request.Category, all, currentParts);
            return Json(filtered);
        }

        // POST: /Builder/CreateOrder (Facade + Builder + Observer)
        [HttpPost]
        public IActionResult CreateOrder([FromBody] CreateOrderRequest request)
        {
            var (success, message, order) = _fulfillmentFacade.PlaceCustomBuildOrder(request);
            if (!success || order == null)
            {
                return BadRequest(new { detail = message });
            }

            return Json(new { success = true, order });
        }
    }
}
