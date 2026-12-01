using System;
using Microsoft.AspNetCore.Mvc;
using PCZoneMVC.Services;

namespace PCZoneMVC.Controllers
{
    public class WarrantyController : Controller
    {
        private readonly IWarrantyService _warrantyService;

        public WarrantyController(IWarrantyService warrantyService)
        {
            _warrantyService = warrantyService;
        }

        public IActionResult Index(string? serial)
        {
            ViewBag.InitialSerial = serial ?? "";
            return View();
        }

        [HttpGet]
        public IActionResult Lookup(string serial)
        {
            if (string.IsNullOrWhiteSpace(serial))
            {
                return Json(new { found = false, message = "Vui lòng nhập mã serial cần tra cứu." });
            }

            var result = _warrantyService.LookupBySerial(serial.Trim());
            return Json(result);
        }
    }
}
