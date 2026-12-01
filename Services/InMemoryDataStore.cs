using System.IO;
using System.Text.Json;
using System;
using System.Collections.Generic;
using System.Linq;
using PCZoneMVC.Models;

namespace PCZoneMVC.Services
{
    public interface IDataStore
    {
        List<Product> GetProducts();
        Product? GetProductById(string id);
        List<Product> GetProductsByCategory(string category);
        (bool Success, string Message) SaveProduct(Product product, bool isEdit);
        (bool Success, string Message) DeleteProduct(string id);

        List<Order> GetOrders();
        Order? GetOrderById(string orderId);
        void AddOrder(Order order);
        void UpdateOrder(Order order);

        List<SerialItem> GetSerialInventory();
        SerialItem? GetSerial(string serialNumber);
        void AddOrUpdateSerial(SerialItem serial);
        void RestockProduct(string productId, int quantity, List<string> serialNumbers);
        List<SerialItem> GetAvailableSerialsByProduct(string productId);
    }

    public class PersistentDataContainer
    {
        public List<Product> Products { get; set; } = new();
        public List<Order> Orders { get; set; } = new();
        public List<SerialItem> Serials { get; set; } = new();
    }

    public class InMemoryDataStore : IDataStore
    {
        // [DESIGN PATTERN: Singleton Pattern - Lazy Thread-Safe Singleton Instance]
        private static readonly Lazy<InMemoryDataStore> _lazyInstance =
            new(() => new InMemoryDataStore());
        public static InMemoryDataStore Instance => _lazyInstance.Value;

        private readonly List<Product> _products = new();
        private readonly List<Order> _orders = new();
        private readonly List<SerialItem> _serials = new();
        private readonly object _lock = new();
        private readonly string _storageFilePath;

        public InMemoryDataStore()
        {
            var dataDir = Path.Combine(Directory.GetCurrentDirectory(), "Data");
            if (!Directory.Exists(dataDir)) Directory.CreateDirectory(dataDir);
            _storageFilePath = Path.Combine(dataDir, "pczone_store_data.json");

            LoadFromDiskOrSeed();
        }

        private void LoadFromDiskOrSeed()
        {
            lock (_lock)
            {
                if (File.Exists(_storageFilePath))
                {
                    try
                    {
                        var json = File.ReadAllText(_storageFilePath);
                        var container = JsonSerializer.Deserialize<PersistentDataContainer>(json);
                        if (container != null && container.Products.Count > 0)
                        {
                            _products.Clear();
                            _products.AddRange(container.Products);

                            _orders.Clear();
                            _orders.AddRange(container.Orders);

                            _serials.Clear();
                            _serials.AddRange(container.Serials);
                            return;
                        }
                    }
                    catch { }
                }

                SeedData();
                SaveToDisk();
            }
        }

        public void SaveToDisk()
        {
            lock (_lock)
            {
                try
                {
                    var container = new PersistentDataContainer
                    {
                        Products = _products,
                        Orders = _orders,
                        Serials = _serials
                    };
                    var json = JsonSerializer.Serialize(container, new JsonSerializerOptions { WriteIndented = true });
                    File.WriteAllText(_storageFilePath, json);
                }
                catch { }
            }
        }

        public List<Product> GetProducts() => _products;
        public Product? GetProductById(string id) => _products.FirstOrDefault(p => p.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
        public List<Product> GetProductsByCategory(string category) => _products.Where(p => p.Category.Equals(category, StringComparison.OrdinalIgnoreCase)).ToList();

        public (bool Success, string Message) SaveProduct(Product product, bool isEdit)
        {
            if (product == null || string.IsNullOrWhiteSpace(product.Name))
                return (false, "Tên sản phẩm không được để trống.");
            if (product.Price <= 0)
                return (false, "Ràng buộc dữ liệu (CK_Products_Price): Đơn giá sản phẩm phải lớn hơn 0!");
            if (product.StockQuantity < 0)
                return (false, "Ràng buộc dữ liệu (CK_Products_Stock): Số lượng tồn kho không được âm!");

            lock (_lock)
            {
                if (!isEdit)
                {
                    if (_products.Any(p => p.Id.Equals(product.Id, StringComparison.OrdinalIgnoreCase)))
                        return (false, $"Vi phạm khóa duy nhất: Mã sản phẩm [{product.Id}] đã tồn tại!");
                    if (_products.Any(p => p.Name.Equals(product.Name.Trim(), StringComparison.OrdinalIgnoreCase)))
                        return (false, $"Vi phạm ràng buộc Unique (UQ_Products_ProductName): Tên sản phẩm [{product.Name}] đã tồn tại!");

                    _products.Insert(0, product);
                }
                else
                {
                    var existing = GetProductById(product.Id);
                    if (existing == null)
                        return (false, "Không tìm thấy sản phẩm cần cập nhật.");
                    if (_products.Any(p => !p.Id.Equals(product.Id, StringComparison.OrdinalIgnoreCase) &&
                                           p.Name.Equals(product.Name.Trim(), StringComparison.OrdinalIgnoreCase)))
                        return (false, $"Vi phạm ràng buộc Unique (UQ_Products_ProductName): Tên sản phẩm [{product.Name}] bị trùng!");

                    var idx = _products.IndexOf(existing);
                    _products[idx] = product;
                }

                SaveToDisk();
            }

            SqlServerSynchronizer.UpsertProduct(product);
            return (true, isEdit ? $"Đã cập nhật sản phẩm [{product.Name}] thành công!" : $"Đã thêm mới sản phẩm [{product.Name}] thành công!");
        }

        public (bool Success, string Message) DeleteProduct(string id)
        {
            lock (_lock)
            {
                var existing = GetProductById(id);
                if (existing == null)
                    return (false, "Không tìm thấy sản phẩm cần xóa.");

                bool usedInOrders = _orders.Any(o => o.Items.Any(i => i.ProductId.Equals(id, StringComparison.OrdinalIgnoreCase)));
                if (usedInOrders)
                    return (false, $"Ràng buộc toàn vẹn tham chiếu (FK_OrderItems_Products): Sản phẩm [{existing.Name}] đã phát sinh trong Hóa đơn nên không được phép xóa!");

                _products.Remove(existing);
                _serials.RemoveAll(s => s.ProductId.Equals(id, StringComparison.OrdinalIgnoreCase) && s.Status == "AVAILABLE");
                SaveToDisk();
            }

            SqlServerSynchronizer.DeleteProduct(id);
            return (true, "Đã xóa sản phẩm khỏi danh mục và CSDL vật lý.");
        }

        public List<Order> GetOrders() => _orders;
        public Order? GetOrderById(string orderId) => _orders.FirstOrDefault(o => o.OrderId.Equals(orderId, StringComparison.OrdinalIgnoreCase));
        public void AddOrder(Order order)
        {
            if (string.IsNullOrWhiteSpace(order.InvoiceNumber))
            {
                order.InvoiceNumber = "HD-" + order.OrderId.Replace("ORD-", "");
            }
            _orders.Insert(0, order);
            SaveToDisk();
            SqlServerSynchronizer.UpsertOrder(order, _products);
        }
        public void UpdateOrder(Order order)
        {
            if (string.IsNullOrWhiteSpace(order.InvoiceNumber))
            {
                order.InvoiceNumber = "HD-" + order.OrderId.Replace("ORD-", "");
            }
            var existing = GetOrderById(order.OrderId);
            if (existing != null)
            {
                var idx = _orders.IndexOf(existing);
                _orders[idx] = order;
                SaveToDisk();
                SqlServerSynchronizer.UpsertOrder(order, _products);
            }
        }

        public List<SerialItem> GetSerialInventory() => _serials;
        public SerialItem? GetSerial(string serialNumber) => _serials.FirstOrDefault(s => s.SerialNumber.Equals(serialNumber.Trim(), StringComparison.OrdinalIgnoreCase));
        public void AddOrUpdateSerial(SerialItem serial)
        {
            var existing = GetSerial(serial.SerialNumber);
            if (existing != null)
            {
                var idx = _serials.IndexOf(existing);
                _serials[idx] = serial;
            }
            else
            {
                _serials.Add(serial);
            }
            SaveToDisk();
            SqlServerSynchronizer.UpsertSerial(serial, GetProductById(serial.ProductId));
        }

        public List<SerialItem> GetAvailableSerialsByProduct(string productId)
        {
            return _serials.Where(s => s.ProductId.Equals(productId, StringComparison.OrdinalIgnoreCase) && s.Status == "AVAILABLE").ToList();
        }

        public void RestockProduct(string productId, int quantity, List<string> serialNumbers)
        {
            var product = GetProductById(productId);
            if (product != null)
            {
                product.StockQuantity += quantity;
                SqlServerSynchronizer.UpsertProduct(product);

                foreach (var sn in serialNumbers)
                {
                    if (string.IsNullOrWhiteSpace(sn)) continue;
                    var cleanSn = sn.Trim().ToUpper();
                    if (!_serials.Any(s => s.SerialNumber.Equals(cleanSn, StringComparison.OrdinalIgnoreCase)))
                    {
                        var sItem = new SerialItem
                        {
                            SerialNumber = cleanSn,
                            ProductId = product.Id,
                            ProductName = product.Name,
                            Status = "AVAILABLE",
                            WarrantyMonths = 36
                        };
                        _serials.Add(sItem);
                        SqlServerSynchronizer.UpsertSerial(sItem, product);
                    }
                }
                SaveToDisk();
            }
        }

        private void SeedData()
        {
            // =========================================================================
            // 1. VI XỬ LÝ (CPU) - GIÁ THỰC TẾ PHONG VŨ / HOÀNG HÀ PC
            // =========================================================================
            _products.AddRange(new[]
            {
                new Product
                {
                    Id = "cpu-intel-12100f", Category = "CPU", Name = "Intel Core i3-12100F (3.3GHz Turbo 4.3GHz, 4C/8T, 58W)", Price = 1950000m,
                    ImageUrl = "https://images.unsplash.com/photo-1555617778-02518510b9fa?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { Socket = "LGA1700", Cores = 4, Threads = 8, BaseClock = "3.3 GHz", TdpWatt = 58, SupportedRam = new() { "DDR4", "DDR5" }, HasIntegratedGpu = false }
                },
                new Product
                {
                    Id = "cpu-intel-12400f", Category = "CPU", Name = "Intel Core i5-12400F (2.5GHz Turbo 4.4GHz, 6C/12T, 65W)", Price = 2790000m,
                    ImageUrl = "https://images.unsplash.com/photo-1591799264318-7e6ef8ddb7ea?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { Socket = "LGA1700", Cores = 6, Threads = 12, BaseClock = "2.5 GHz", TdpWatt = 65, SupportedRam = new() { "DDR4", "DDR5" }, HasIntegratedGpu = false }
                },
                new Product
                {
                    Id = "cpu-intel-13400f", Category = "CPU", Name = "Intel Core i5-13400F (2.5GHz Turbo 4.6GHz, 10C/16T, 65W)", Price = 4490000m,
                    ImageUrl = "https://images.unsplash.com/photo-1555617778-02518510b9fa?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { Socket = "LGA1700", Cores = 10, Threads = 16, BaseClock = "2.5 GHz", TdpWatt = 65, SupportedRam = new() { "DDR4", "DDR5" }, HasIntegratedGpu = false }
                },
                new Product
                {
                    Id = "cpu-intel-14600k", Category = "CPU", Name = "Intel Core i5-14600K (3.5GHz Turbo 5.3GHz, 14C/20T, 125W)", Price = 7490000m,
                    ImageUrl = "https://images.unsplash.com/photo-1591799264318-7e6ef8ddb7ea?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { Socket = "LGA1700", Cores = 14, Threads = 20, BaseClock = "3.5 GHz", TdpWatt = 125, SupportedRam = new() { "DDR4", "DDR5" }, HasIntegratedGpu = true }
                },
                new Product
                {
                    Id = "cpu-intel-14700k", Category = "CPU", Name = "Intel Core i7-14700K (3.4GHz Turbo 5.6GHz, 20C/28T, 253W)", Price = 10690000m,
                    ImageUrl = "https://images.unsplash.com/photo-1555617778-02518510b9fa?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { Socket = "LGA1700", Cores = 20, Threads = 28, BaseClock = "3.4 GHz", TdpWatt = 253, SupportedRam = new() { "DDR4", "DDR5" }, HasIntegratedGpu = true }
                },
                new Product
                {
                    Id = "cpu-intel-14900k", Category = "CPU", Name = "Intel Core i9-14900K (3.2GHz Turbo 6.0GHz, 24C/32T, 253W)", Price = 14290000m,
                    ImageUrl = "https://images.unsplash.com/photo-1591799264318-7e6ef8ddb7ea?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { Socket = "LGA1700", Cores = 24, Threads = 32, BaseClock = "3.2 GHz", TdpWatt = 253, SupportedRam = new() { "DDR4", "DDR5" }, HasIntegratedGpu = true }
                },
                new Product
                {
                    Id = "cpu-amd-5600", Category = "CPU", Name = "AMD Ryzen 5 5600 (3.5GHz Turbo 4.4GHz, 6C/12T, 65W)", Price = 2690000m,
                    ImageUrl = "https://images.unsplash.com/photo-1591799264318-7e6ef8ddb7ea?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { Socket = "AM4", Cores = 6, Threads = 12, BaseClock = "3.5 GHz", TdpWatt = 65, SupportedRam = new() { "DDR4" }, HasIntegratedGpu = false }
                },
                new Product
                {
                    Id = "cpu-amd-5700x", Category = "CPU", Name = "AMD Ryzen 7 5700X (3.4GHz Turbo 4.6GHz, 8C/16T, 65W)", Price = 3990000m,
                    ImageUrl = "https://images.unsplash.com/photo-1591799264318-7e6ef8ddb7ea?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { Socket = "AM4", Cores = 8, Threads = 16, BaseClock = "3.4 GHz", TdpWatt = 65, SupportedRam = new() { "DDR4" }, HasIntegratedGpu = false }
                },
                new Product
                {
                    Id = "cpu-amd-7600", Category = "CPU", Name = "AMD Ryzen 5 7600 (3.8GHz Turbo 5.1GHz, 6C/12T, 65W)", Price = 4890000m,
                    ImageUrl = "https://images.unsplash.com/photo-1591799264318-7e6ef8ddb7ea?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { Socket = "AM5", Cores = 6, Threads = 12, BaseClock = "3.8 GHz", TdpWatt = 65, SupportedRam = new() { "DDR5" }, HasIntegratedGpu = true }
                },
                new Product
                {
                    Id = "cpu-amd-7600x", Category = "CPU", Name = "AMD Ryzen 5 7600X (4.7GHz Turbo 5.3GHz, 6C/12T, 105W)", Price = 5290000m,
                    ImageUrl = "https://images.unsplash.com/photo-1591799264318-7e6ef8ddb7ea?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { Socket = "AM5", Cores = 6, Threads = 12, BaseClock = "4.7 GHz", TdpWatt = 105, SupportedRam = new() { "DDR5" }, HasIntegratedGpu = true }
                },
                new Product
                {
                    Id = "cpu-amd-7800x3d", Category = "CPU", Name = "AMD Ryzen 7 7800X3D (4.2GHz Turbo 5.0GHz, 8C/16T, 120W, 3D V-Cache)", Price = 11490000m,
                    ImageUrl = "https://images.unsplash.com/photo-1591799264318-7e6ef8ddb7ea?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { Socket = "AM5", Cores = 8, Threads = 16, BaseClock = "4.2 GHz", TdpWatt = 120, SupportedRam = new() { "DDR5" }, HasIntegratedGpu = true }
                },
                new Product
                {
                    Id = "cpu-amd-7950x", Category = "CPU", Name = "AMD Ryzen 9 7950X (4.5GHz Turbo 5.7GHz, 16C/32T, 170W)", Price = 14890000m,
                    ImageUrl = "https://images.unsplash.com/photo-1591799264318-7e6ef8ddb7ea?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { Socket = "AM5", Cores = 16, Threads = 32, BaseClock = "4.5 GHz", TdpWatt = 170, SupportedRam = new() { "DDR5" }, HasIntegratedGpu = true }
                }
            });

            // =========================================================================
            // 2. BO MẠCH CHỦ (MAINBOARD) - GIÁ THỰC TẾ
            // =========================================================================
            _products.AddRange(new[]
            {
                new Product
                {
                    Id = "mb-h610m-k", Category = "MAINBOARD", Name = "ASUS PRIME H610M-K D4 (LGA1700, Micro-ATX)", Price = 1790000m,
                    ImageUrl = "https://images.unsplash.com/photo-1518770660439-4636190af475?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { Socket = "LGA1700", RamType = "DDR4", RamSlots = 2, MaxRamGb = 64, FormFactor = "Micro-ATX", TdpWatt = 30 }
                },
                new Product
                {
                    Id = "mb-b760m-d4", Category = "MAINBOARD", Name = "Gigabyte B760M GAMING PLUS WIFI DDR4 (Micro-ATX)", Price = 2990000m,
                    ImageUrl = "https://images.unsplash.com/photo-1518770660439-4636190af475?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { Socket = "LGA1700", RamType = "DDR4", RamSlots = 4, MaxRamGb = 128, FormFactor = "Micro-ATX", TdpWatt = 35 }
                },
                new Product
                {
                    Id = "mb-b760m-d5", Category = "MAINBOARD", Name = "MSI B760M GAMING PLUS WIFI DDR5 (Micro-ATX)", Price = 3590000m,
                    ImageUrl = "https://images.unsplash.com/photo-1518770660439-4636190af475?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { Socket = "LGA1700", RamType = "DDR5", RamSlots = 4, MaxRamGb = 192, FormFactor = "Micro-ATX", TdpWatt = 35 }
                },
                new Product
                {
                    Id = "mb-b760-tuf", Category = "MAINBOARD", Name = "ASUS TUF GAMING B760-PLUS WIFI DDR5 (ATX)", Price = 4690000m,
                    ImageUrl = "https://images.unsplash.com/photo-1518770660439-4636190af475?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { Socket = "LGA1700", RamType = "DDR5", RamSlots = 4, MaxRamGb = 192, FormFactor = "ATX", TdpWatt = 45 }
                },
                new Product
                {
                    Id = "mb-z790-tomahawk", Category = "MAINBOARD", Name = "MSI MAG Z790 TOMAHAWK MAX WIFI DDR5 (ATX)", Price = 7290000m,
                    ImageUrl = "https://images.unsplash.com/photo-1518770660439-4636190af475?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { Socket = "LGA1700", RamType = "DDR5", RamSlots = 4, MaxRamGb = 192, FormFactor = "ATX", TdpWatt = 50 }
                },
                new Product
                {
                    Id = "mb-b760-itx", Category = "MAINBOARD", Name = "ASUS ROG STRIX B760-I GAMING WIFI (Mini-ITX)", Price = 5490000m,
                    ImageUrl = "https://images.unsplash.com/photo-1518770660439-4636190af475?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { Socket = "LGA1700", RamType = "DDR5", RamSlots = 2, MaxRamGb = 96, FormFactor = "Mini-ITX", TdpWatt = 35 }
                },
                new Product
                {
                    Id = "mb-b550m-ds3h", Category = "MAINBOARD", Name = "Gigabyte B550M DS3H (AM4, Micro-ATX)", Price = 2090000m,
                    ImageUrl = "https://images.unsplash.com/photo-1518770660439-4636190af475?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { Socket = "AM4", RamType = "DDR4", RamSlots = 4, MaxRamGb = 128, FormFactor = "Micro-ATX", TdpWatt = 30 }
                },
                new Product
                {
                    Id = "mb-b550-tuf", Category = "MAINBOARD", Name = "ASUS TUF GAMING B550-PLUS (AM4, ATX)", Price = 3490000m,
                    ImageUrl = "https://images.unsplash.com/photo-1518770660439-4636190af475?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { Socket = "AM4", RamType = "DDR4", RamSlots = 4, MaxRamGb = 128, FormFactor = "ATX", TdpWatt = 35 }
                },
                new Product
                {
                    Id = "mb-a620m", Category = "MAINBOARD", Name = "MSI PRO A620M-E (AM5, Micro-ATX, DDR5)", Price = 2190000m,
                    ImageUrl = "https://images.unsplash.com/photo-1518770660439-4636190af475?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { Socket = "AM5", RamType = "DDR5", RamSlots = 2, MaxRamGb = 96, FormFactor = "Micro-ATX", TdpWatt = 30 }
                },
                new Product
                {
                    Id = "mb-b650m-a", Category = "MAINBOARD", Name = "MSI PRO B650M-A WIFI (AM5, Micro-ATX, DDR5)", Price = 3590000m,
                    ImageUrl = "https://images.unsplash.com/photo-1518770660439-4636190af475?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { Socket = "AM5", RamType = "DDR5", RamSlots = 4, MaxRamGb = 192, FormFactor = "Micro-ATX", TdpWatt = 35 }
                },
                new Product
                {
                    Id = "mb-b650-tuf", Category = "MAINBOARD", Name = "ASUS TUF GAMING B650-PLUS WIFI (AM5, ATX, DDR5)", Price = 4890000m,
                    ImageUrl = "https://images.unsplash.com/photo-1518770660439-4636190af475?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { Socket = "AM5", RamType = "DDR5", RamSlots = 4, MaxRamGb = 192, FormFactor = "ATX", TdpWatt = 40 }
                },
                new Product
                {
                    Id = "mb-x670-aorus", Category = "MAINBOARD", Name = "Gigabyte X670 AORUS ELITE AX (AM5, ATX, DDR5)", Price = 7990000m,
                    ImageUrl = "https://images.unsplash.com/photo-1518770660439-4636190af475?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { Socket = "AM5", RamType = "DDR5", RamSlots = 4, MaxRamGb = 192, FormFactor = "ATX", TdpWatt = 50 }
                },
                // --- THƯƠNG HIỆU ASROCK ---
                new Product
                {
                    Id = "mb-asrock-h610m", Category = "MAINBOARD", Name = "ASRock H610M-HVS/M.2 R2.0 (LGA1700, DDR4, Micro-ATX)", Price = 1590000m,
                    ImageUrl = "https://images.unsplash.com/photo-1518770660439-4636190af475?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { Socket = "LGA1700", RamType = "DDR4", RamSlots = 2, MaxRamGb = 64, FormFactor = "Micro-ATX", TdpWatt = 25 }
                },
                new Product
                {
                    Id = "mb-asrock-b760m", Category = "MAINBOARD", Name = "ASRock B760M PG Lightning (LGA1700, DDR5, Micro-ATX)", Price = 3190000m,
                    ImageUrl = "https://images.unsplash.com/photo-1518770660439-4636190af475?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { Socket = "LGA1700", RamType = "DDR5", RamSlots = 4, MaxRamGb = 192, FormFactor = "Micro-ATX", TdpWatt = 35 }
                },
                new Product
                {
                    Id = "mb-asrock-b550m", Category = "MAINBOARD", Name = "ASRock B550M Pro4 (AM4, DDR4, Micro-ATX)", Price = 2290000m,
                    ImageUrl = "https://images.unsplash.com/photo-1518770660439-4636190af475?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { Socket = "AM4", RamType = "DDR4", RamSlots = 4, MaxRamGb = 128, FormFactor = "Micro-ATX", TdpWatt = 30 }
                },
                new Product
                {
                    Id = "mb-asrock-b650m", Category = "MAINBOARD", Name = "ASRock B650M-HDV/M.2 (AM5, DDR5, Micro-ATX)", Price = 2890000m,
                    ImageUrl = "https://images.unsplash.com/photo-1518770660439-4636190af475?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { Socket = "AM5", RamType = "DDR5", RamSlots = 2, MaxRamGb = 96, FormFactor = "Micro-ATX", TdpWatt = 35 }
                },
                new Product
                {
                    Id = "mb-asrock-b650-steel", Category = "MAINBOARD", Name = "ASRock B650 Steel Legend WiFi (AM5, ATX, DDR5 Trắng Bạc)", Price = 5490000m,
                    ImageUrl = "https://images.unsplash.com/photo-1518770660439-4636190af475?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { Socket = "AM5", RamType = "DDR5", RamSlots = 4, MaxRamGb = 192, FormFactor = "ATX", TdpWatt = 45 }
                },
                // --- THƯƠNG HIỆU COLORFUL ---
                new Product
                {
                    Id = "mb-color-b760m", Category = "MAINBOARD", Name = "Colorful CVN B760M FROZEN WIFI V20 (LGA1700, DDR5, Trắng)", Price = 3390000m,
                    ImageUrl = "https://images.unsplash.com/photo-1518770660439-4636190af475?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { Socket = "LGA1700", RamType = "DDR5", RamSlots = 4, MaxRamGb = 192, FormFactor = "Micro-ATX", TdpWatt = 35 }
                },
                new Product
                {
                    Id = "mb-color-b650m", Category = "MAINBOARD", Name = "Colorful CVN B650M GAMING FROZEN V14 (AM5, DDR5, Trắng)", Price = 3290000m,
                    ImageUrl = "https://images.unsplash.com/photo-1518770660439-4636190af475?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { Socket = "AM5", RamType = "DDR5", RamSlots = 4, MaxRamGb = 192, FormFactor = "Micro-ATX", TdpWatt = 35 }
                },
                // --- GIGABYTE GAMING X ---
                new Product
                {
                    Id = "mb-giga-b650-gaming", Category = "MAINBOARD", Name = "Gigabyte B650 GAMING X AX (AM5, ATX, DDR5)", Price = 4790000m,
                    ImageUrl = "https://images.unsplash.com/photo-1518770660439-4636190af475?w=500&auto=format&fit=crop",
                    StockQuantity = 12,
                    Specs = new HardwareSpecs { Socket = "AM5", RamType = "DDR5", RamSlots = 4, MaxRamGb = 192, FormFactor = "ATX", TdpWatt = 35 }
                },
                new Product
                {
                    Id = "ram-corsair-32g-d5", Category = "RAM", Name = "Corsair Vengeance RGB 32GB (2x16GB) DDR5 6000MHz", Price = 3290000m,
                    ImageUrl = "https://images.unsplash.com/photo-1562976540-1502c2145186?w=500&auto=format&fit=crop",
                    StockQuantity = 18,
                    Specs = new HardwareSpecs { RamType = "DDR5", CapacityGb = 32, SpeedMhz = 6000, ModuleCount = 2, TdpWatt = 16 }
                },
                new Product
                {
                    Id = "ram-gskill-32g-d5", Category = "RAM", Name = "G.Skill Trident Z5 RGB 32GB (2x16GB) DDR5 6400MHz", Price = 3590000m,
                    ImageUrl = "https://images.unsplash.com/photo-1562976540-1502c2145186?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { RamType = "DDR5", CapacityGb = 32, SpeedMhz = 6400, ModuleCount = 2, TdpWatt = 16 }
                },
                // --- THƯƠNG HIỆU G.SKILL ---
                new Product
                {
                    Id = "ram-gsk-rip-16g-d4", Category = "RAM", Name = "G.Skill Ripjaws V 16GB (1x16GB) DDR4 3200MHz", Price = 890000m,
                    ImageUrl = "https://images.unsplash.com/photo-1562976540-1502c2145186?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { RamType = "DDR4", CapacityGb = 16, SpeedMhz = 3200, ModuleCount = 1, TdpWatt = 8 }
                },
                new Product
                {
                    Id = "ram-gsk-s5-32g-d5", Category = "RAM", Name = "G.Skill Ripjaws S5 32GB (2x16GB) DDR5 6000MHz", Price = 2690000m,
                    ImageUrl = "https://images.unsplash.com/photo-1562976540-1502c2145186?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { RamType = "DDR5", CapacityGb = 32, SpeedMhz = 6000, ModuleCount = 2, TdpWatt = 15 }
                },
                // --- THƯƠNG HIỆU TEAMGROUP ---
                new Product
                {
                    Id = "ram-tg-vulcan-16g-d4", Category = "RAM", Name = "TeamGroup T-Force Vulcan Z 16GB (1x16GB) DDR4 3200MHz", Price = 850000m,
                    ImageUrl = "https://images.unsplash.com/photo-1562976540-1502c2145186?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { RamType = "DDR4", CapacityGb = 16, SpeedMhz = 3200, ModuleCount = 1, TdpWatt = 8 }
                },
                new Product
                {
                    Id = "ram-tg-delta-32g-d5", Category = "RAM", Name = "TeamGroup T-Force Delta RGB 32GB (2x16GB) DDR5 6000MHz White", Price = 2890000m,
                    ImageUrl = "https://images.unsplash.com/photo-1562976540-1502c2145186?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { RamType = "DDR5", CapacityGb = 32, SpeedMhz = 6000, ModuleCount = 2, TdpWatt = 15 }
                },
                // --- THƯƠNG HIỆU ADATA / XPG ---
                new Product
                {
                    Id = "ram-adata-d35g-16g-d4", Category = "RAM", Name = "ADATA XPG SPECTRIX D35G RGB 16GB (1x16GB) DDR4 3200MHz", Price = 950000m,
                    ImageUrl = "https://images.unsplash.com/photo-1562976540-1502c2145186?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { RamType = "DDR4", CapacityGb = 16, SpeedMhz = 3200, ModuleCount = 1, TdpWatt = 9 }
                },
                new Product
                {
                    Id = "ram-adata-lancer-32g-d5", Category = "RAM", Name = "ADATA XPG Lancer Blade RGB 32GB (2x16GB) DDR5 6000MHz", Price = 2950000m,
                    ImageUrl = "https://images.unsplash.com/photo-1562976540-1502c2145186?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { RamType = "DDR5", CapacityGb = 32, SpeedMhz = 6000, ModuleCount = 2, TdpWatt = 15 }
                },
                // --- THƯƠNG HIỆU CRUCIAL ---
                new Product
                {
                    Id = "ram-cru-pro-16g-d4", Category = "RAM", Name = "Crucial Pro 16GB (1x16GB) DDR4 3200MHz", Price = 890000m,
                    ImageUrl = "https://images.unsplash.com/photo-1562976540-1502c2145186?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { RamType = "DDR4", CapacityGb = 16, SpeedMhz = 3200, ModuleCount = 1, TdpWatt = 8 }
                },
                new Product
                {
                    Id = "ram-cru-pro-32g-d5", Category = "RAM", Name = "Crucial Pro 32GB (2x16GB) DDR5 5600MHz", Price = 2490000m,
                    ImageUrl = "https://images.unsplash.com/photo-1562976540-1502c2145186?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { RamType = "DDR5", CapacityGb = 32, SpeedMhz = 5600, ModuleCount = 2, TdpWatt = 14 }
                }
            });

            // =========================================================================
            // 4. CARD MÀN HÌNH (VGA) - GIÁ THỰC TẾ
            // =========================================================================
            _products.AddRange(new[]
            {
                new Product
                {
                    Id = "vga-gtx1650", Category = "VGA", Name = "ASUS Dual GeForce GTX 1650 4GB GDDR6", Price = 3590000m,
                    ImageUrl = "https://images.unsplash.com/photo-1587202372775-e229f172b9d7?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { VramGb = 4, LengthMm = 204, TdpWatt = 75, RecommendedPsuWatt = 450 }
                },
                new Product
                {
                    Id = "vga-rtx3060", Category = "VGA", Name = "MSI GeForce RTX 3060 VENTUS 2X 12G OC", Price = 7290000m,
                    ImageUrl = "https://images.unsplash.com/photo-1587202372775-e229f172b9d7?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { VramGb = 12, LengthMm = 235, TdpWatt = 170, RecommendedPsuWatt = 550 }
                },
                new Product
                {
                    Id = "vga-rtx4060-asus", Category = "VGA", Name = "ASUS Dual GeForce RTX 4060 EVO OC 8GB", Price = 7990000m,
                    ImageUrl = "https://images.unsplash.com/photo-1587202372775-e229f172b9d7?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { VramGb = 8, LengthMm = 227, TdpWatt = 115, RecommendedPsuWatt = 550 }
                },
                new Product
                {
                    Id = "vga-rtx4060-giga", Category = "VGA", Name = "Gigabyte GeForce RTX 4060 EAGLE OC 8G (3 Quạt)", Price = 8690000m,
                    ImageUrl = "https://images.unsplash.com/photo-1587202372775-e229f172b9d7?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { VramGb = 8, LengthMm = 272, TdpWatt = 115, RecommendedPsuWatt = 550 }
                },
                new Product
                {
                    Id = "vga-rtx4060ti", Category = "VGA", Name = "MSI GeForce RTX 4060 Ti VENTUS 2X BLACK 8G OC", Price = 10890000m,
                    ImageUrl = "https://images.unsplash.com/photo-1587202372775-e229f172b9d7?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { VramGb = 8, LengthMm = 199, TdpWatt = 160, RecommendedPsuWatt = 550 }
                },
                new Product
                {
                    Id = "vga-rtx4070super", Category = "VGA", Name = "MSI GeForce RTX 4070 SUPER 12G VENTUS 2X", Price = 16990000m,
                    ImageUrl = "https://images.unsplash.com/photo-1587202372775-e229f172b9d7?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { VramGb = 12, LengthMm = 242, TdpWatt = 220, RecommendedPsuWatt = 650 }
                },
                new Product
                {
                    Id = "vga-rtx4070tisuper", Category = "VGA", Name = "MSI GeForce RTX 4070 Ti SUPER 16G VENTUS 3X", Price = 23490000m,
                    ImageUrl = "https://images.unsplash.com/photo-1587202372775-e229f172b9d7?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { VramGb = 16, LengthMm = 308, TdpWatt = 285, RecommendedPsuWatt = 750 }
                },
                new Product
                {
                    Id = "vga-rtx4080super", Category = "VGA", Name = "ASUS TUF Gaming GeForce RTX 4080 SUPER 16GB", Price = 29990000m,
                    ImageUrl = "https://images.unsplash.com/photo-1587202372775-e229f172b9d7?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { VramGb = 16, LengthMm = 348, TdpWatt = 320, RecommendedPsuWatt = 750 }
                },
                new Product
                {
                    Id = "vga-rtx4090", Category = "VGA", Name = "MSI GeForce RTX 4090 GAMING X TRIO 24G", Price = 54990000m,
                    ImageUrl = "https://images.unsplash.com/photo-1587202372775-e229f172b9d7?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { VramGb = 24, LengthMm = 337, TdpWatt = 450, RecommendedPsuWatt = 850 }
                },
                new Product
                {
                    Id = "vga-rx7600", Category = "VGA", Name = "ASUS Dual Radeon RX 7600 EVO OC 8GB", Price = 6890000m,
                    ImageUrl = "https://images.unsplash.com/photo-1587202372775-e229f172b9d7?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { VramGb = 8, LengthMm = 205, TdpWatt = 165, RecommendedPsuWatt = 550 }
                },
                new Product
                {
                    Id = "vga-rx7700xt", Category = "VGA", Name = "Gigabyte Radeon RX 7700 XT GAMING OC 12G", Price = 12490000m,
                    ImageUrl = "https://images.unsplash.com/photo-1587202372775-e229f172b9d7?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { VramGb = 12, LengthMm = 301, TdpWatt = 245, RecommendedPsuWatt = 700 }
                },
                // --- THƯƠNG HIỆU ZOTAC ---
                new Product
                {
                    Id = "vga-zotac-rtx3050", Category = "VGA", Name = "ZOTAC GAMING GeForce RTX 3050 6GB GDDR6 Solo", Price = 4690000m,
                    ImageUrl = "https://images.unsplash.com/photo-1587202372775-e229f172b9d7?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { VramGb = 6, LengthMm = 173, TdpWatt = 70, RecommendedPsuWatt = 450 }
                },
                new Product
                {
                    Id = "vga-zotac-rtx4060", Category = "VGA", Name = "ZOTAC GAMING GeForce RTX 4060 8GB Twin Edge OC", Price = 7890000m,
                    ImageUrl = "https://images.unsplash.com/photo-1587202372775-e229f172b9d7?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { VramGb = 8, LengthMm = 222, TdpWatt = 115, RecommendedPsuWatt = 550 }
                },
                new Product
                {
                    Id = "vga-zotac-rtx4070s", Category = "VGA", Name = "ZOTAC GAMING GeForce RTX 4070 SUPER Twin Edge 12GB", Price = 16490000m,
                    ImageUrl = "https://images.unsplash.com/photo-1587202372775-e229f172b9d7?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { VramGb = 12, LengthMm = 234, TdpWatt = 220, RecommendedPsuWatt = 650 }
                },
                new Product
                {
                    Id = "vga-zotac-rtx4070tis", Category = "VGA", Name = "ZOTAC GAMING GeForce RTX 4070 Ti SUPER Trinity 16GB", Price = 22890000m,
                    ImageUrl = "https://images.unsplash.com/photo-1587202372775-e229f172b9d7?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { VramGb = 16, LengthMm = 306, TdpWatt = 285, RecommendedPsuWatt = 750 }
                },
                // --- THƯƠNG HIỆU COLORFUL / IGAME ---
                new Product
                {
                    Id = "vga-color-rtx4060", Category = "VGA", Name = "Colorful GeForce RTX 4060 NB DUO 8G-V (2 Quạt Đỏ Đen)", Price = 7790000m,
                    ImageUrl = "https://images.unsplash.com/photo-1587202372775-e229f172b9d7?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { VramGb = 8, LengthMm = 248, TdpWatt = 115, RecommendedPsuWatt = 550 }
                },
                new Product
                {
                    Id = "vga-igame-rtx4060-w", Category = "VGA", Name = "Colorful iGame GeForce RTX 4060 Ultra W DUO OC 8GB Trắng", Price = 8490000m,
                    ImageUrl = "https://images.unsplash.com/photo-1587202372775-e229f172b9d7?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { VramGb = 8, LengthMm = 255, TdpWatt = 115, RecommendedPsuWatt = 550 }
                },
                // --- THƯƠNG HIỆU SAPPHIRE (AMD TOP TIER) ---
                new Product
                {
                    Id = "vga-saph-rx6600", Category = "VGA", Name = "Sapphire PULSE AMD Radeon RX 6600 8GB", Price = 5490000m,
                    ImageUrl = "https://images.unsplash.com/photo-1587202372775-e229f172b9d7?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { VramGb = 8, LengthMm = 193, TdpWatt = 140, RecommendedPsuWatt = 500 }
                },
                new Product
                {
                    Id = "vga-saph-rx7600", Category = "VGA", Name = "Sapphire PULSE AMD Radeon RX 7600 8GB", Price = 6690000m,
                    ImageUrl = "https://images.unsplash.com/photo-1587202372775-e229f172b9d7?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { VramGb = 8, LengthMm = 204, TdpWatt = 165, RecommendedPsuWatt = 550 }
                },
                new Product
                {
                    Id = "vga-saph-rx7800xt", Category = "VGA", Name = "Sapphire NITRO+ AMD Radeon RX 7800 XT 16GB", Price = 15990000m,
                    ImageUrl = "https://images.unsplash.com/photo-1587202372775-e229f172b9d7?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { VramGb = 16, LengthMm = 320, TdpWatt = 288, RecommendedPsuWatt = 750 }
                },
                // --- THƯƠNG HIỆU GALAX ---
                new Product
                {
                    Id = "vga-galax-rtx4060", Category = "VGA", Name = "Galax GeForce RTX 4060 1-Click OC 2X 8GB", Price = 7690000m,
                    ImageUrl = "https://images.unsplash.com/photo-1587202372775-e229f172b9d7?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { VramGb = 8, LengthMm = 237, TdpWatt = 115, RecommendedPsuWatt = 550 }
                },
                new Product
                {
                    Id = "vga-galax-rtx4070s", Category = "VGA", Name = "Galax GeForce RTX 4070 SUPER 1-Click OC 2X 12GB", Price = 16390000m,
                    ImageUrl = "https://images.unsplash.com/photo-1587202372775-e229f172b9d7?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { VramGb = 12, LengthMm = 238, TdpWatt = 220, RecommendedPsuWatt = 650 }
                }
            });

            // =========================================================================
            // 5. Ổ CỨNG (SSD NVME) - GIÁ THỰC TẾ
            // =========================================================================
            _products.AddRange(new[]
            {
                new Product
                {
                    Id = "ssd-kng-500g", Category = "STORAGE", Name = "Kingston NV2 500GB PCIe 4.0 NVMe M.2", Price = 1090000m,
                    ImageUrl = "https://images.unsplash.com/photo-1597872200969-2b65d56bd16b?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { Capacity = "500GB", ReadSpeed = "3500 MB/s", TdpWatt = 4 }
                },
                new Product
                {
                    Id = "ssd-kng-1tb", Category = "STORAGE", Name = "Kingston NV2 1TB PCIe 4.0 NVMe M.2", Price = 1690000m,
                    ImageUrl = "https://images.unsplash.com/photo-1597872200969-2b65d56bd16b?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { Capacity = "1TB", ReadSpeed = "3500 MB/s", TdpWatt = 5 }
                },
                new Product
                {
                    Id = "ssd-sam-980-500g", Category = "STORAGE", Name = "Samsung 980 500GB PCIe 3.0 NVMe M.2", Price = 1390000m,
                    ImageUrl = "https://images.unsplash.com/photo-1597872200969-2b65d56bd16b?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { Capacity = "500GB", ReadSpeed = "3100 MB/s", TdpWatt = 4 }
                },
                new Product
                {
                    Id = "ssd-sam-980pro-1tb", Category = "STORAGE", Name = "Samsung 980 PRO 1TB PCIe 4.0 NVMe M.2", Price = 2490000m,
                    ImageUrl = "https://images.unsplash.com/photo-1597872200969-2b65d56bd16b?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { Capacity = "1TB", ReadSpeed = "7000 MB/s", TdpWatt = 6 }
                },
                new Product
                {
                    Id = "ssd-sam-990pro-1tb", Category = "STORAGE", Name = "Samsung 990 PRO 1TB PCIe 4.0 NVMe M.2 (Top Speed)", Price = 2890000m,
                    ImageUrl = "https://images.unsplash.com/photo-1597872200969-2b65d56bd16b?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { Capacity = "1TB", ReadSpeed = "7450 MB/s", TdpWatt = 7 }
                },
                new Product
                {
                    Id = "ssd-sam-990pro-2tb", Category = "STORAGE", Name = "Samsung 990 PRO 2TB PCIe 4.0 NVMe M.2", Price = 4890000m,
                    ImageUrl = "https://images.unsplash.com/photo-1597872200969-2b65d56bd16b?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { Capacity = "2TB", ReadSpeed = "7450 MB/s", TdpWatt = 8 }
                },
                new Product
                {
                    Id = "ssd-wd-sn850x-1tb", Category = "STORAGE", Name = "WD Black SN850X 1TB PCIe Gen4 NVMe M.2", Price = 2690000m,
                    ImageUrl = "https://images.unsplash.com/photo-1597872200969-2b65d56bd16b?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { Capacity = "1TB", ReadSpeed = "7300 MB/s", TdpWatt = 6 }
                },
                // --- THƯƠNG HIỆU WESTERN DIGITAL (WD) ---
                new Product
                {
                    Id = "ssd-wd-sn580-500g", Category = "STORAGE", Name = "WD Blue SN580 500GB PCIe Gen4 NVMe M.2", Price = 1190000m,
                    ImageUrl = "https://images.unsplash.com/photo-1597872200969-2b65d56bd16b?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { Capacity = "500GB", ReadSpeed = "4000 MB/s", TdpWatt = 4 }
                },
                new Product
                {
                    Id = "ssd-wd-sn580-1tb", Category = "STORAGE", Name = "WD Blue SN580 1TB PCIe Gen4 NVMe M.2", Price = 1790000m,
                    ImageUrl = "https://images.unsplash.com/photo-1597872200969-2b65d56bd16b?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { Capacity = "1TB", ReadSpeed = "4150 MB/s", TdpWatt = 5 }
                },
                new Product
                {
                    Id = "ssd-wd-sn770-1tb", Category = "STORAGE", Name = "WD Black SN770 1TB PCIe Gen4 NVMe M.2", Price = 2190000m,
                    ImageUrl = "https://images.unsplash.com/photo-1597872200969-2b65d56bd16b?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { Capacity = "1TB", ReadSpeed = "5150 MB/s", TdpWatt = 5 }
                },
                new Product
                {
                    Id = "hdd-wd-blue-2tb", Category = "STORAGE", Name = "WD Blue 2TB HDD 3.5 inch 7200RPM (Ổ cứng phụ lưu trữ lớn)", Price = 1650000m,
                    ImageUrl = "https://images.unsplash.com/photo-1597872200969-2b65d56bd16b?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { Capacity = "2TB", ReadSpeed = "210 MB/s", TdpWatt = 6 }
                },
                // --- THƯƠNG HIỆU CRUCIAL ---
                new Product
                {
                    Id = "ssd-cru-p3plus-1tb", Category = "STORAGE", Name = "Crucial P3 Plus 1TB PCIe 4.0 3D NAND NVMe M.2", Price = 1690000m,
                    ImageUrl = "https://images.unsplash.com/photo-1597872200969-2b65d56bd16b?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { Capacity = "1TB", ReadSpeed = "5000 MB/s", TdpWatt = 5 }
                },
                new Product
                {
                    Id = "ssd-cru-t500-1tb", Category = "STORAGE", Name = "Crucial T500 1TB PCIe Gen4 NVMe M.2 (7300 MB/s)", Price = 2490000m,
                    ImageUrl = "https://images.unsplash.com/photo-1597872200969-2b65d56bd16b?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { Capacity = "1TB", ReadSpeed = "7300 MB/s", TdpWatt = 6 }
                },
                // --- THƯƠNG HIỆU LEXAR ---
                new Product
                {
                    Id = "ssd-lexar-nm790-1tb", Category = "STORAGE", Name = "Lexar NM790 1TB PCIe Gen4x4 NVMe M.2", Price = 2190000m,
                    ImageUrl = "https://images.unsplash.com/photo-1597872200969-2b65d56bd16b?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { Capacity = "1TB", ReadSpeed = "7400 MB/s", TdpWatt = 5 }
                },
                new Product
                {
                    Id = "ssd-lexar-nm790-2tb", Category = "STORAGE", Name = "Lexar NM790 2TB PCIe Gen4x4 NVMe M.2", Price = 3990000m,
                    ImageUrl = "https://images.unsplash.com/photo-1597872200969-2b65d56bd16b?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { Capacity = "2TB", ReadSpeed = "7400 MB/s", TdpWatt = 7 }
                },
                // --- THƯƠNG HIỆU SEAGATE ---
                new Product
                {
                    Id = "hdd-sea-barracuda-2tb", Category = "STORAGE", Name = "Seagate Barracuda 2TB HDD 3.5 inch 7200RPM (Ổ cứng phụ)", Price = 1690000m,
                    ImageUrl = "https://images.unsplash.com/photo-1597872200969-2b65d56bd16b?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { Capacity = "2TB", ReadSpeed = "220 MB/s", TdpWatt = 6 }
                },
                new Product
                {
                    Id = "ssd-sea-firecuda-1tb", Category = "STORAGE", Name = "Seagate FireCuda 530 1TB PCIe Gen4 M.2 NVMe", Price = 2990000m,
                    ImageUrl = "https://images.unsplash.com/photo-1597872200969-2b65d56bd16b?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { Capacity = "1TB", ReadSpeed = "7300 MB/s", TdpWatt = 6 }
                }
            });

            // =========================================================================
            // 6. BỘ NGUỒN (PSU) - GIÁ THỰC TẾ
            // =========================================================================
            _products.AddRange(new[]
            {
                new Product
                {
                    Id = "psu-cm-500w", Category = "PSU", Name = "Cooler Master Elite V3 500W", Price = 890000m,
                    ImageUrl = "https://images.unsplash.com/photo-1587202372634-32705e3bf49c?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { Wattage = 500, Efficiency = "Standard", FormFactor = "ATX" }
                },
                new Product
                {
                    Id = "psu-msi-550w", Category = "PSU", Name = "MSI MAG A550BN 550W 80 Plus Bronze", Price = 1090000m,
                    ImageUrl = "https://images.unsplash.com/photo-1587202372634-32705e3bf49c?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { Wattage = 550, Efficiency = "80 Plus Bronze", FormFactor = "ATX" }
                },
                new Product
                {
                    Id = "psu-msi-650w", Category = "PSU", Name = "MSI MAG A650BN 650W 80 Plus Bronze", Price = 1290000m,
                    ImageUrl = "https://images.unsplash.com/photo-1587202372634-32705e3bf49c?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { Wattage = 650, Efficiency = "80 Plus Bronze", FormFactor = "ATX" }
                },
                new Product
                {
                    Id = "psu-cor-750w-cv", Category = "PSU", Name = "Corsair CV750 750W 80 Plus Bronze", Price = 1590000m,
                    ImageUrl = "https://images.unsplash.com/photo-1587202372634-32705e3bf49c?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { Wattage = 750, Efficiency = "80 Plus Bronze", FormFactor = "ATX" }
                },
                new Product
                {
                    Id = "psu-cor-750w-rme", Category = "PSU", Name = "Corsair RM750e 750W 80 Plus Gold ATX 3.0 (Full Modular)", Price = 2690000m,
                    ImageUrl = "https://images.unsplash.com/photo-1587202372634-32705e3bf49c?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { Wattage = 750, Efficiency = "80 Plus Gold", FormFactor = "ATX" }
                },
                new Product
                {
                    Id = "psu-msi-850w", Category = "PSU", Name = "MSI MAG A850GL PCIE5 850W 80 Plus Gold (PCIe 5.0)", Price = 2990000m,
                    ImageUrl = "https://images.unsplash.com/photo-1587202372634-32705e3bf49c?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { Wattage = 850, Efficiency = "80 Plus Gold", FormFactor = "ATX" }
                },
                new Product
                {
                    Id = "psu-cor-850w-rmx", Category = "PSU", Name = "Corsair RM850x 850W 80 Plus Gold (Full Modular)", Price = 3590000m,
                    ImageUrl = "https://images.unsplash.com/photo-1587202372634-32705e3bf49c?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { Wattage = 850, Efficiency = "80 Plus Gold", FormFactor = "ATX" }
                },
                new Product
                {
                    Id = "psu-cor-1000w", Category = "PSU", Name = "Corsair RM1000x 1000W 80 Plus Gold", Price = 4890000m,
                    ImageUrl = "https://images.unsplash.com/photo-1587202372634-32705e3bf49c?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { Wattage = 1000, Efficiency = "80 Plus Gold", FormFactor = "ATX" }
                },
                // --- THƯƠNG HIỆU SEASONIC (ĐỈNH CAO NGUỒN PC) ---
                new Product
                {
                    Id = "psu-sea-s12-550w", Category = "PSU", Name = "Seasonic S12III 550W 80 Plus Bronze", Price = 1290000m,
                    ImageUrl = "https://images.unsplash.com/photo-1587202372634-32705e3bf49c?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { Wattage = 550, Efficiency = "80 Plus Bronze", FormFactor = "ATX" }
                },
                new Product
                {
                    Id = "psu-sea-b12-650w", Category = "PSU", Name = "Seasonic B12 BC-650 650W 80 Plus Bronze", Price = 1590000m,
                    ImageUrl = "https://images.unsplash.com/photo-1587202372634-32705e3bf49c?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { Wattage = 650, Efficiency = "80 Plus Bronze", FormFactor = "ATX" }
                },
                new Product
                {
                    Id = "psu-sea-gx-750w", Category = "PSU", Name = "Seasonic Focus GX-750 750W 80 Plus Gold (Full Modular)", Price = 2790000m,
                    ImageUrl = "https://images.unsplash.com/photo-1587202372634-32705e3bf49c?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { Wattage = 750, Efficiency = "80 Plus Gold", FormFactor = "ATX" }
                },
                new Product
                {
                    Id = "psu-sea-gx-850w", Category = "PSU", Name = "Seasonic Focus GX-850 850W 80 Plus Gold ATX 3.0 PCIe 5.0", Price = 3690000m,
                    ImageUrl = "https://images.unsplash.com/photo-1587202372634-32705e3bf49c?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { Wattage = 850, Efficiency = "80 Plus Gold", FormFactor = "ATX" }
                },
                new Product
                {
                    Id = "psu-sea-vertex-1000w", Category = "PSU", Name = "Seasonic Vertex GX-1000 1000W 80 Plus Gold ATX 3.0", Price = 5490000m,
                    ImageUrl = "https://images.unsplash.com/photo-1587202372634-32705e3bf49c?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { Wattage = 1000, Efficiency = "80 Plus Gold", FormFactor = "ATX" }
                },
                // --- THƯƠNG HIỆU ASUS ---
                new Product
                {
                    Id = "psu-asus-tuf-650b", Category = "PSU", Name = "ASUS TUF Gaming 650B 650W 80 Plus Bronze", Price = 1690000m,
                    ImageUrl = "https://images.unsplash.com/photo-1587202372634-32705e3bf49c?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { Wattage = 650, Efficiency = "80 Plus Bronze", FormFactor = "ATX" }
                },
                new Product
                {
                    Id = "psu-asus-tuf-750g", Category = "PSU", Name = "ASUS TUF Gaming 750G 750W 80 Plus Gold ATX 3.0", Price = 2890000m,
                    ImageUrl = "https://images.unsplash.com/photo-1587202372634-32705e3bf49c?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { Wattage = 750, Efficiency = "80 Plus Gold", FormFactor = "ATX" }
                },
                new Product
                {
                    Id = "psu-asus-rog-850g", Category = "PSU", Name = "ASUS ROG Strix 850G Aura Edition 850W 80 Plus Gold", Price = 4190000m,
                    ImageUrl = "https://images.unsplash.com/photo-1587202372634-32705e3bf49c?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { Wattage = 850, Efficiency = "80 Plus Gold", FormFactor = "ATX" }
                },
                // --- THƯƠNG HIỆU DEEPCOOL ---
                new Product
                {
                    Id = "psu-dc-pk550d", Category = "PSU", Name = "DeepCool PK550D 550W 80 Plus Bronze", Price = 1050000m,
                    ImageUrl = "https://images.unsplash.com/photo-1587202372634-32705e3bf49c?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { Wattage = 550, Efficiency = "80 Plus Bronze", FormFactor = "ATX" }
                },
                new Product
                {
                    Id = "psu-dc-pk650d", Category = "PSU", Name = "DeepCool PK650D 650W 80 Plus Bronze", Price = 1250000m,
                    ImageUrl = "https://images.unsplash.com/photo-1587202372634-32705e3bf49c?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { Wattage = 650, Efficiency = "80 Plus Bronze", FormFactor = "ATX" }
                },
                new Product
                {
                    Id = "psu-dc-pn750m", Category = "PSU", Name = "DeepCool PN750M 750W 80 Plus Gold ATX 3.1 PCIe 5.1", Price = 2490000m,
                    ImageUrl = "https://images.unsplash.com/photo-1587202372634-32705e3bf49c?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { Wattage = 750, Efficiency = "80 Plus Gold", FormFactor = "ATX" }
                },
                // --- THƯƠNG HIỆU BE QUIET! ---
                new Product
                {
                    Id = "psu-bq-sp10-650w", Category = "PSU", Name = "be quiet! System Power 10 650W 80 Plus Bronze (Siêu Êm)", Price = 1490000m,
                    ImageUrl = "https://images.unsplash.com/photo-1587202372634-32705e3bf49c?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { Wattage = 650, Efficiency = "80 Plus Bronze", FormFactor = "ATX" }
                },
                new Product
                {
                    Id = "psu-bq-pp12-750w", Category = "PSU", Name = "be quiet! Pure Power 12 M 750W 80 Plus Gold ATX 3.0", Price = 2890000m,
                    ImageUrl = "https://images.unsplash.com/photo-1587202372634-32705e3bf49c?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { Wattage = 750, Efficiency = "80 Plus Gold", FormFactor = "ATX" }
                },
                // --- THƯƠNG HIỆU GIGABYTE ---
                new Product
                {
                    Id = "psu-giga-p650b", Category = "PSU", Name = "Gigabyte P650B 650W 80 Plus Bronze", Price = 1290000m,
                    ImageUrl = "https://images.unsplash.com/photo-1587202372634-32705e3bf49c?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { Wattage = 650, Efficiency = "80 Plus Bronze", FormFactor = "ATX" }
                },
                new Product
                {
                    Id = "psu-giga-ud850gm", Category = "PSU", Name = "Gigabyte UD850GM PG5 850W 80 Plus Gold PCIe 5.0", Price = 2990000m,
                    ImageUrl = "https://images.unsplash.com/photo-1587202372634-32705e3bf49c?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { Wattage = 850, Efficiency = "80 Plus Gold", FormFactor = "ATX" }
                }
            });

            // =========================================================================
            // 7. VỎ MÁY TÍNH (CASE) - GIÁ THỰC TẾ
            // =========================================================================
            _products.AddRange(new[]
            {
                new Product
                {
                    Id = "case-xig-nyx", Category = "CASE", Name = "Xigmatek NYX 3F RGB (Mini Tower kèm 3 Fan)", Price = 690000m,
                    ImageUrl = "https://images.unsplash.com/photo-1587202372775-e229f172b9d7?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { FormFactor = "Mini Tower", SupportedMotherboards = new() { "Micro-ATX", "Mini-ITX" }, MaxGpuLengthMm = 320, MaxCoolerHeightMm = 160 }
                },
                new Product
                {
                    Id = "case-xig-aqua", Category = "CASE", Name = "Xigmatek Aqua M Lite 3GF (Micro-ATX Kính Vô Cực Bể Cá)", Price = 790000m,
                    ImageUrl = "https://images.unsplash.com/photo-1587202372775-e229f172b9d7?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { FormFactor = "Micro-ATX Bể Cá", SupportedMotherboards = new() { "Micro-ATX", "Mini-ITX" }, MaxGpuLengthMm = 330, MaxCoolerHeightMm = 165 }
                },
                new Product
                {
                    Id = "case-montech-x3", Category = "CASE", Name = "Montech X3 Mesh Black (Mid Tower, 6 Fan RGB)", Price = 1190000m,
                    ImageUrl = "https://images.unsplash.com/photo-1587202372775-e229f172b9d7?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { FormFactor = "Mid Tower", SupportedMotherboards = new() { "ATX", "Micro-ATX", "Mini-ITX" }, MaxGpuLengthMm = 305, MaxCoolerHeightMm = 160 }
                },
                new Product
                {
                    Id = "case-nzxt-h5", Category = "CASE", Name = "NZXT H5 Flow Black (Mid Tower, Luồng Gió Tối Ưu)", Price = 2190000m,
                    ImageUrl = "https://images.unsplash.com/photo-1587202372775-e229f172b9d7?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { FormFactor = "Mid Tower", SupportedMotherboards = new() { "ATX", "Micro-ATX", "Mini-ITX" }, MaxGpuLengthMm = 365, MaxCoolerHeightMm = 165 }
                },
                new Product
                {
                    Id = "case-cor-4000d", Category = "CASE", Name = "Corsair 4000D Airflow Black (Mid Tower)", Price = 2190000m,
                    ImageUrl = "https://images.unsplash.com/photo-1587202372775-e229f172b9d7?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { FormFactor = "Mid Tower", SupportedMotherboards = new() { "ATX", "Micro-ATX", "Mini-ITX" }, MaxGpuLengthMm = 360, MaxCoolerHeightMm = 170 }
                },
                new Product
                {
                    Id = "case-lianli-o11", Category = "CASE", Name = "Lian Li O11 Dynamic EVO Black (Kính Cường Lực Đẳng Cấp)", Price = 3790000m,
                    ImageUrl = "https://images.unsplash.com/photo-1587202372775-e229f172b9d7?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { FormFactor = "Mid Tower", SupportedMotherboards = new() { "ATX", "Micro-ATX", "Mini-ITX" }, MaxGpuLengthMm = 422, MaxCoolerHeightMm = 167 }
                },
                new Product
                {
                    Id = "case-cm-nr200p", Category = "CASE", Name = "Cooler Master MasterBox NR200P Black (Mini-ITX)", Price = 1890000m,
                    ImageUrl = "https://images.unsplash.com/photo-1587202372775-e229f172b9d7?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { FormFactor = "Mini-ITX", SupportedMotherboards = new() { "Mini-ITX" }, MaxGpuLengthMm = 330, MaxCoolerHeightMm = 155 }
                },
                // --- THƯƠNG HIỆU DEEPCOOL ---
                new Product
                {
                    Id = "case-dc-cc560", Category = "CASE", Name = "DeepCool CC560 V2 Black (Mid Tower, 4 Fan LED)", Price = 990000m,
                    ImageUrl = "https://images.unsplash.com/photo-1587202372775-e229f172b9d7?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { FormFactor = "Mid Tower", SupportedMotherboards = new() { "ATX", "Micro-ATX", "Mini-ITX" }, MaxGpuLengthMm = 370, MaxCoolerHeightMm = 163 }
                },
                new Product
                {
                    Id = "case-dc-ch560", Category = "CASE", Name = "DeepCool CH560 Digital Black (Màn hình nhiệt độ CPU/GPU)", Price = 2090000m,
                    ImageUrl = "https://images.unsplash.com/photo-1587202372775-e229f172b9d7?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { FormFactor = "Mid Tower", SupportedMotherboards = new() { "ATX", "Micro-ATX", "Mini-ITX" }, MaxGpuLengthMm = 380, MaxCoolerHeightMm = 175 }
                },
                // --- THƯƠNG HIỆU FRACTAL DESIGN ---
                new Product
                {
                    Id = "case-fd-pop-air", Category = "CASE", Name = "Fractal Design Pop Air RGB TG Black (Mid Tower Thụy Điển)", Price = 2390000m,
                    ImageUrl = "https://images.unsplash.com/photo-1587202372775-e229f172b9d7?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { FormFactor = "Mid Tower", SupportedMotherboards = new() { "ATX", "Micro-ATX", "Mini-ITX" }, MaxGpuLengthMm = 405, MaxCoolerHeightMm = 170 }
                },
                new Product
                {
                    Id = "case-fd-north", Category = "CASE", Name = "Fractal Design North Charcoal Black (Mặt Gỗ Tự Nhiên Siêu Sang)", Price = 3990000m,
                    ImageUrl = "https://images.unsplash.com/photo-1587202372775-e229f172b9d7?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { FormFactor = "Mid Tower", SupportedMotherboards = new() { "ATX", "Micro-ATX", "Mini-ITX" }, MaxGpuLengthMm = 355, MaxCoolerHeightMm = 170 }
                },
                // --- THƯƠNG HIỆU SAMA ---
                new Product
                {
                    Id = "case-sama-3502", Category = "CASE", Name = "SAMA 3502 Black (Micro-ATX Bể Cá Kính Vô Cực)", Price = 690000m,
                    ImageUrl = "https://images.unsplash.com/photo-1587202372775-e229f172b9d7?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { FormFactor = "Micro-ATX Bể Cá", SupportedMotherboards = new() { "Micro-ATX", "Mini-ITX" }, MaxGpuLengthMm = 320, MaxCoolerHeightMm = 160 }
                },
                new Product
                {
                    Id = "case-sama-4503", Category = "CASE", Name = "SAMA 4503 White (Mid Tower Bể Cá 2 Mặt Kính Trắng)", Price = 1190000m,
                    ImageUrl = "https://images.unsplash.com/photo-1587202372775-e229f172b9d7?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { FormFactor = "Mid Tower", SupportedMotherboards = new() { "ATX", "Micro-ATX", "Mini-ITX" }, MaxGpuLengthMm = 400, MaxCoolerHeightMm = 165 }
                },
                // --- THƯƠNG HIỆU PHANTEKS ---
                new Product
                {
                    Id = "case-phan-xt-pro", Category = "CASE", Name = "Phanteks XT Pro Ultra Black (Mid Tower, 4 Fan D-RGB 140mm)", Price = 1990000m,
                    ImageUrl = "https://images.unsplash.com/photo-1587202372775-e229f172b9d7?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { FormFactor = "Mid Tower", SupportedMotherboards = new() { "ATX", "Micro-ATX", "Mini-ITX" }, MaxGpuLengthMm = 415, MaxCoolerHeightMm = 184 }
                },
                new Product
                {
                    Id = "case-phan-nv5", Category = "CASE", Name = "Phanteks NV5 Black (Kính Vô Cực Toàn Cảnh Showroom)", Price = 2690000m,
                    ImageUrl = "https://images.unsplash.com/photo-1587202372775-e229f172b9d7?w=500&auto=format&fit=crop&q=80",
                    Specs = new HardwareSpecs { FormFactor = "Mid Tower Bể Cá", SupportedMotherboards = new() { "ATX", "Micro-ATX", "Mini-ITX" }, MaxGpuLengthMm = 440, MaxCoolerHeightMm = 180 }
                }
            });

            // =========================================================================
            // MÃ SERIAL NUMBER CHUẨN ĐỊNH DẠNG HÃNG SẢN XUẤT (INTEL, AMD, ASUS, MSI...)
            // =========================================================================
            _serials.AddRange(new[]
            {
                // AMD CPU Serial chuẩn 13 ký tự mã vạch
                new SerialItem
                {
                    SerialNumber = "9JB5728V30192", ProductId = "cpu-amd-7600x", ProductName = "AMD Ryzen 5 7600X",
                    Status = "SOLD", OrderId = "ORD-2026-001", WarrantyMonths = 36, ActivationDate = "2026-03-15",
                    ExpiryDate = "2029-03-15", CustomerName = "Nguyễn Văn An", CustomerPhone = "0912345678"
                },
                // ASUS Mainboard Serial chuẩn 15 ký tự chữ hoa
                new SerialItem
                {
                    SerialNumber = "N9M0CX01928348A", ProductId = "mb-b650-tuf", ProductName = "ASUS TUF GAMING B650-PLUS WIFI",
                    Status = "SOLD", OrderId = "ORD-2026-001", WarrantyMonths = 36, ActivationDate = "2026-03-15",
                    ExpiryDate = "2029-03-15", CustomerName = "Nguyễn Văn An", CustomerPhone = "0912345678",
                    RmaHistory = new()
                    {
                        new RmaRecord { Date = "2026-05-10", Issue = "Lỗi cổng LAN không nhận mạng", Action = "Đã cập nhật lại firmware BIOS chuẩn hãng ASUS", Status = "RESOLVED" }
                    }
                },
                // Corsair RAM Serial chuẩn 16 số
                new SerialItem
                {
                    SerialNumber = "2341872100458921", ProductId = "ram-cor-rgb-32g-d5", ProductName = "Corsair Vengeance RGB 32GB (2x16GB) DDR5 6000MHz",
                    Status = "SOLD", OrderId = "ORD-2026-001", WarrantyMonths = 36, ActivationDate = "2026-03-15",
                    ExpiryDate = "2029-03-15", CustomerName = "Nguyễn Văn An", CustomerPhone = "0912345678"
                },
                // MSI VGA Serial chuẩn mã 602-Vxxx-xxxx
                new SerialItem
                {
                    SerialNumber = "602-V513-090B2311004581", ProductId = "vga-rtx4070super", ProductName = "MSI GeForce RTX 4070 SUPER 12G VENTUS 2X",
                    Status = "SOLD", OrderId = "ORD-2026-001", WarrantyMonths = 36, ActivationDate = "2026-03-15",
                    ExpiryDate = "2029-03-15", CustomerName = "Nguyễn Văn An", CustomerPhone = "0912345678"
                },
                // Samsung SSD Serial chuẩn S...
                new SerialItem
                {
                    SerialNumber = "S6B1NS0W301928K", ProductId = "ssd-sam-980pro-1tb", ProductName = "Samsung 980 PRO 1TB PCIe 4.0 NVMe M.2",
                    Status = "SOLD", OrderId = "ORD-2026-001", WarrantyMonths = 36, ActivationDate = "2026-03-15",
                    ExpiryDate = "2029-03-15", CustomerName = "Nguyễn Văn An", CustomerPhone = "0912345678"
                },
                // Corsair PSU Serial chuẩn 16 số
                new SerialItem
                {
                    SerialNumber = "2402891200381920", ProductId = "psu-cor-750w-rme", ProductName = "Corsair RM750e 750W 80 Plus Gold ATX 3.0",
                    Status = "SOLD", OrderId = "ORD-2026-001", WarrantyMonths = 60, ActivationDate = "2026-03-15",
                    ExpiryDate = "2031-03-15", CustomerName = "Nguyễn Văn An", CustomerPhone = "0912345678"
                },
                // Intel CPU Serial chuẩn FPO
                new SerialItem
                {
                    SerialNumber = "L339H412-01928", ProductId = "cpu-intel-13400f", ProductName = "Intel Core i5-13400F",
                    Status = "SOLD", OrderId = "ORD-2026-002", WarrantyMonths = 36, ActivationDate = "2026-11-25",
                    ExpiryDate = "2029-11-25", CustomerName = "Lê Thị Mai", CustomerPhone = "0987654321"
                },
                // Gigabyte Mainboard Serial chuẩn SN...
                new SerialItem
                {
                    SerialNumber = "SN234501004812", ProductId = "mb-b760m-d4", ProductName = "Gigabyte B760M GAMING PLUS WIFI DDR4",
                    Status = "SOLD", OrderId = "ORD-2026-002", WarrantyMonths = 36, ActivationDate = "2026-11-25",
                    ExpiryDate = "2029-11-25", CustomerName = "Lê Thị Mai", CustomerPhone = "0987654321"
                },
                // Kingston RAM Serial chuẩn barcode
                new SerialItem
                {
                    SerialNumber = "9905743-019.A00LF", ProductId = "ram-kng-16g-d4", ProductName = "Kingston Fury Beast 16GB (2x8GB) DDR4 3200MHz",
                    Status = "SOLD", OrderId = "ORD-2026-002", WarrantyMonths = 36, ActivationDate = "2026-11-25",
                    ExpiryDate = "2029-11-25", CustomerName = "Lê Thị Mai", CustomerPhone = "0987654321"
                },
                // ASUS VGA Serial chuẩn N...
                new SerialItem
                {
                    SerialNumber = "N8M0CX04928120B", ProductId = "vga-rtx4060-asus", ProductName = "ASUS Dual GeForce RTX 4060 EVO OC 8GB",
                    Status = "SOLD", OrderId = "ORD-2026-002", WarrantyMonths = 36, ActivationDate = "2026-11-25",
                    ExpiryDate = "2029-11-25", CustomerName = "Lê Thị Mai", CustomerPhone = "0987654321"
                }
            });

            // =========================================================================
            // CÁC ĐƠN HÀNG MẪU (SỬ DỤNG MÃ SERIAL CHUẨN HÃNG)
            // =========================================================================
            _orders.Add(new Order
                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                       OrderItem { ProductId = "ram-cor-rgb-32g-d5", Name = "Corsair Vengeance RGB 32GB (2x16GB) DDR5 6000MHz", Price = 3290000m, Serial = "2341872100458921" },
                    new OrderItem { ProductId = "vga-rtx4070super", Name = "MSI GeForce RTX 4070 SUPER 12G VENTUS 2X", Price = 16990000m, Serial = "602-V513-090B2311004581" },
                    new OrderItem { ProductId = "ssd-sam-980pro-1tb", Name = "Samsung 980 PRO 1TB PCIe 4.0 NVMe M.2", Price = 2490000m, Serial = "S6B1NS0W301928K" },
                    new OrderItem { ProductId = "psu-cor-750w-rme", Name = "Corsair RM750e 750W 80 Plus Gold ATX 3.0", Price = 2690000m, Serial = "2402891200381920" },
                    new OrderItem { ProductId = "case-nzxt-h5", Name = "NZXT H5 Flow Black", Price = 2190000m, Serial = "NZ5F2311009841" }
                }
            });

            _orders.Add(new Order
            {
                OrderId = "ORD-2026-002",
                InvoiceNumber = "HD-2026-0002",
                CustomerName = "Nguyễn Thu Trang",
                Phone = "0987654321",
                Address = "125 Nguyễn Trãi, Thanh Xuân, Hà Nội",
                Status = OrderStatus.ASSEMBLING_AND_TESTING,
                CreatedAt = "2026-11-25 14:15",
                IsCustomBuild = true,
                TotalAmount = 16420000m,
                TestNotes = "Đang lắp ráp hoàn thiện đi dây nguồn và cài đặt Windows 11 Pro test tải.",
                Technician = "Nguyễn Tuấn Tú (KCS-02)",
                Items = new()
                {
                    new OrderItem { ProductId = "cpu-intel-13400f", Name = "Intel Core i5-13400F", Price = 4490000m, Serial = "L339H412-01928" },
                    new OrderItem { ProductId = "mb-b760m-d4", Name = "Gigabyte B760M GAMING PLUS WIFI DDR4", Price = 2990000m, Serial = "SN234501004812" },
                    new OrderItem { ProductId = "ram-kng-16g-d4", Name = "Kingston Fury Beast 16GB (2x8GB) DDR4 3200MHz", Price = 950000m, Serial = "9905743-019.A00LF" },
                    new OrderItem { ProductId = "vga-rtx4060-asus", Name = "ASUS Dual GeForce RTX 4060 EVO OC 8GB", Price = 7990000m, Serial = "N8M0CX04928120B" }
                }
            });

            _orders.Add(new Order
            {
                OrderId = "ORD-2026-003",
                InvoiceNumber = "HD-2026-0003",
                CustomerName = "Phạm Quốc Bảo",
                Phone = "0905112233",
                Address = "48 Giải Phóng, Hai Bà Trưng, Hà Nội",
                Status = OrderStatus.QC_PASSED,
                CreatedAt = "2026-11-27 10:05",
                IsCustomBuild = true,
                TotalAmount = 15470000m,
                TestNotes = "Đã test FurMark 20 phút max 64 độ C, SSD đọc 7410 MB/s, cập nhật BIOS mới nhất. Đạt KCS.",
                Technician = "Lê Văn Kiên (KCS-01)",
                Items = new()
                {
                    new OrderItem { ProductId = "cpu-intel-13400f", Name = "Intel Core i5-13400F", Price = 4490000m, Serial = "L519H882104" },
                    new OrderItem { ProductId = "mb-b760m-d4", Name = "Gigabyte B760M GAMING PLUS WIFI DDR4", Price = 2990000m, Serial = "SN2401993812" },
                    new OrderItem { ProductId = "vga-rtx4060-asus", Name = "ASUS Dual GeForce RTX 4060 EVO OC 8GB", Price = 7990000m, Serial = "N7M0CX771029" }
                }
            });

            _orders.Add(new Order
            {
                OrderId = "ORD-2026-004",
                InvoiceNumber = "HD-2026-0004",
                CustomerName = "Vũ Hải Nam",
                Phone = "0936889900",
                Address = "KĐT Mỹ Đình 1, Nam Từ Liêm, Hà Nội",
                Status = OrderStatus.SHIPPING,
                CreatedAt = "2026-11-28 16:40",
                IsCustomBuild = false,
                TotalAmount = 10480000m,
                TestNotes = "Đơn mua lẻ combo nâng cấp VGA + SSD, đã kiểm tra ngoại quan và dán tem niêm phong.",
                Technician = "Nguyễn Tuấn Tú (KCS-02)",
                Items = new()
                {
                    new OrderItem { ProductId = "vga-rtx4060-asus", Name = "ASUS Dual GeForce RTX 4060 EVO OC 8GB", Price = 7990000m, Serial = "N6M0CX339182" },
                    new OrderItem { ProductId = "ssd-sam-980pro-1tb", Name = "Samsung 980 PRO 1TB PCIe 4.0 NVMe M.2", Price = 2490000m, Serial = "S6B1NS0W882910M" }
                }
            });

            _orders.Add(new Order
            {
                OrderId = "ORD-2026-005",
                InvoiceNumber = "HD-2026-0005",
                CustomerName = "Đặng Khánh Linh",
                Phone = "0978223344",
                Address = "89 Xuân Thủy, Cầu Giấy, Hà Nội",
                Status = OrderStatus.CONFIRMED,
                CreatedAt = "2026-11-30 11:20",
                IsCustomBuild = true,
                TotalAmount = 13470000m,
                TestNotes = "",
                Technician = "Chưa chỉ định",
                Items = new()
                {
                    new OrderItem { ProductId = "cpu-amd-7600x", Name = "AMD Ryzen 5 7600X", Price = 5290000m, Serial = "" },
                    new OrderItem { ProductId = "mb-b650-tuf", Name = "ASUS TUF GAMING B650-PLUS WIFI", Price = 4890000m, Serial = "" },
                    new OrderItem { ProductId = "ram-cor-rgb-32g-d5", Name = "Corsair Vengeance RGB 32GB (2x16GB) DDR5 6000MHz", Price = 3290000m, Serial = "" }
                }
            });

            _orders.Add(new Order
            {
                OrderId = "ORD-2026-006",
                InvoiceNumber = "HD-2026-0006",
                CustomerName = "Hoàng Đức Anh",
                Phone = "0944556677",
                Address = "210 Đội Cấn, Ba Đình, Hà Nội",
                Status = OrderStatus.PENDING,
                CreatedAt = "2026-12-01 20:10",
                IsCustomBuild = false,
                TotalAmount = 7990000m,
                TestNotes = "",
                Technician = "Chưa chỉ định",
                Items = new()
                {
                    new OrderItem { ProductId = "vga-rtx4060-asus", Name = "ASUS Dual GeForce RTX 4060 EVO OC 8GB", Price = 7990000m, Serial = "" }
                }
            });
        }
    }
}
