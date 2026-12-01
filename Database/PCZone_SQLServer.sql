-- =============================================================================
-- KỊCH BẢN CÀI ĐẶT CƠ SỞ DỮ LIỆU VẬT LÝ SQL SERVER - HỆ THỐNG PCZONE PRO
-- Đề tài: Xây dựng Hệ thống Thương mại điện tử Bán Linh kiện PC & Build Cấu hình Tự động
-- Sinh viên thực hiện: Lê Hoàng Anh - MSV: 231230705 - Lớp: CNTT 3 - K64
-- Đầy đủ: Thực thể (7 bảng), Primary Keys, Foreign Keys, Unique Keys, Check Constraints
-- và dữ liệu mẫu (>= 6 bản ghi thực tế cho mỗi bảng).
-- =============================================================================

USE master;
GO

IF DB_ID(N'PCZoneDB') IS NOT NULL
BEGIN
    ALTER DATABASE PCZoneDB SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
    DROP DATABASE PCZoneDB;
END
GO

CREATE DATABASE PCZoneDB;
GO

USE PCZoneDB;
GO

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

-- =============================================================================
-- 1. BẢNG CATEGORIES (Danh mục loại linh kiện phần cứng)
-- =============================================================================
CREATE TABLE Categories (
    CategoryCode VARCHAR(20) NOT NULL,
    CategoryName NVARCHAR(100) NOT NULL,
    DisplayOrder INT NOT NULL,
    Description NVARCHAR(255) NULL,
    CONSTRAINT PK_Categories PRIMARY KEY (CategoryCode),
    CONSTRAINT UQ_Categories_CategoryName UNIQUE (CategoryName),
    CONSTRAINT CK_Categories_DisplayOrder CHECK (DisplayOrder > 0)
);
GO

-- =============================================================================
-- 2. BẢNG PRODUCTS (Sản phẩm / Linh kiện PC - Phân hệ SP)
-- =============================================================================
CREATE TABLE Products (
    ProductId VARCHAR(50) NOT NULL,
    SkuCode VARCHAR(50) NOT NULL,
    CategoryCode VARCHAR(20) NOT NULL,
    ProductName NVARCHAR(255) NOT NULL,
    Price DECIMAL(18, 2) NOT NULL,
    StockQuantity INT NOT NULL CONSTRAINT DF_Products_Stock DEFAULT (0),
    ImageUrl NVARCHAR(500) NULL,
    IsActive BIT NOT NULL CONSTRAINT DF_Products_IsActive DEFAULT (1),
    CONSTRAINT PK_Products PRIMARY KEY (ProductId),
    CONSTRAINT UQ_Products_SkuCode UNIQUE (SkuCode),
    CONSTRAINT UQ_Products_ProductName UNIQUE (ProductName),
    CONSTRAINT FK_Products_Categories FOREIGN KEY (CategoryCode) REFERENCES Categories(CategoryCode),
    CONSTRAINT CK_Products_Price CHECK (Price > 0),
    CONSTRAINT CK_Products_Stock CHECK (StockQuantity >= 0)
);
GO

-- =============================================================================
-- 3. BẢNG HARDWARESPECS (Thông số kỹ thuật đối soát ma trận tương thích 1 - 1)
-- =============================================================================
CREATE TABLE HardwareSpecs (
    SpecsId INT IDENTITY(1,1) NOT NULL,
    ProductId VARCHAR(50) NOT NULL,
    Socket VARCHAR(30) NULL,
    Cores INT NOT NULL DEFAULT (0),
    Threads INT NOT NULL DEFAULT (0),
    RamType VARCHAR(20) NULL,
    RamSlots INT NOT NULL DEFAULT (0),
    FormFactor VARCHAR(30) NULL,
    CapacityGb INT NOT NULL DEFAULT (0),
    SpeedMhz INT NOT NULL DEFAULT (0),
    VramGb INT NOT NULL DEFAULT (0),
    LengthMm INT NOT NULL DEFAULT (0),
    MaxGpuLengthMm INT NOT NULL DEFAULT (0),
    SupportedMotherboards VARCHAR(100) NULL,
    TdpWatt INT NOT NULL DEFAULT (0),
    Wattage INT NOT NULL DEFAULT (0),
    Efficiency VARCHAR(50) NULL,
    HasIntegratedGpu BIT NOT NULL DEFAULT (0),
    Capacity VARCHAR(50) NULL,
    ReadSpeed VARCHAR(50) NULL,
    InterfaceType VARCHAR(50) NULL,
    CONSTRAINT PK_HardwareSpecs PRIMARY KEY (SpecsId),
    CONSTRAINT UQ_HardwareSpecs_ProductId UNIQUE (ProductId),
    CONSTRAINT FK_HardwareSpecs_Products FOREIGN KEY (ProductId) REFERENCES Products(ProductId) ON DELETE CASCADE,
    CONSTRAINT CK_Specs_RamType CHECK (RamType IS NULL OR RamType IN ('DDR4', 'DDR5')),
    CONSTRAINT CK_Specs_RamSlots CHECK (RamSlots BETWEEN 0 AND 8),
    CONSTRAINT CK_Specs_TdpWatt CHECK (TdpWatt >= 0),
    CONSTRAINT CK_Specs_LengthMm CHECK (LengthMm >= 0),
    CONSTRAINT CK_Specs_MaxGpuLengthMm CHECK (MaxGpuLengthMm >= 0),
    CONSTRAINT CK_Specs_Wattage CHECK (Wattage >= 0)
);
GO

-- =============================================================================
-- 4. BẢNG ORDERS (Hóa đơn / Đơn đặt hàng & Lắp ráp PC - Phân hệ HĐ)
-- =============================================================================
CREATE TABLE Orders (
    OrderId VARCHAR(50) NOT NULL,
    InvoiceNumber VARCHAR(50) NOT NULL,
    CustomerName NVARCHAR(150) NOT NULL,
    Phone VARCHAR(20) NOT NULL,
    Address NVARCHAR(300) NOT NULL,
    Status VARCHAR(40) NOT NULL CONSTRAINT DF_Orders_Status DEFAULT ('PENDING'),
    CreatedAt DATETIME NOT NULL CONSTRAINT DF_Orders_CreatedAt DEFAULT (GETDATE()),
    IsCustomBuild BIT NOT NULL CONSTRAINT DF_Orders_IsCustomBuild DEFAULT (1),
    TotalAmount DECIMAL(18, 2) NOT NULL,
    Technician NVARCHAR(100) NULL,
    TestNotes NVARCHAR(MAX) NULL,
    CONSTRAINT PK_Orders PRIMARY KEY (OrderId),
    CONSTRAINT UQ_Orders_InvoiceNumber UNIQUE (InvoiceNumber),
    CONSTRAINT CK_Orders_Phone CHECK (LEN(Phone) >= 9),
    CONSTRAINT CK_Orders_TotalAmount CHECK (TotalAmount >= 0),
    CONSTRAINT CK_Orders_Status CHECK (Status IN (
        'PENDING', 'CONFIRMED', 'ASSEMBLING_AND_TESTING', 'QC_PASSED',
        'PACKAGING', 'SHIPPING', 'DELIVERED', 'RMA_PROCESSING', 'CANCELLED'
    ))
);
GO

-- =============================================================================
-- 5. BẢNG ORDERITEMS (Chi tiết Hóa đơn - Danh sách sản phẩm trong HĐ)
-- =============================================================================
CREATE TABLE OrderItems (
    OrderItemId INT IDENTITY(1,1) NOT NULL,
    OrderId VARCHAR(50) NOT NULL,
    ProductId VARCHAR(50) NOT NULL,
    ItemName NVARCHAR(255) NOT NULL,
    UnitPrice DECIMAL(18, 2) NOT NULL,
    SerialNumber VARCHAR(100) NULL,
    CONSTRAINT PK_OrderItems PRIMARY KEY (OrderItemId),
    CONSTRAINT FK_OrderItems_Orders FOREIGN KEY (OrderId) REFERENCES Orders(OrderId) ON DELETE CASCADE,
    CONSTRAINT FK_OrderItems_Products FOREIGN KEY (ProductId) REFERENCES Products(ProductId),
    CONSTRAINT CK_OrderItems_UnitPrice CHECK (UnitPrice > 0)
);
GO

-- Unique Index có điều kiện: Mỗi mã Serial khi đã gán vào dòng hóa đơn phải là duy nhất toàn hệ thống
CREATE UNIQUE INDEX UX_OrderItems_Serial_NotNull
ON OrderItems(SerialNumber)
WHERE SerialNumber IS NOT NULL AND SerialNumber <> '';
GO

-- =============================================================================
-- 6. BẢNG SERIALITEMS (Quản lý kho Serial Number & Thời hạn bảo hành từng món)
-- =============================================================================
CREATE TABLE SerialItems (
    SerialNumber VARCHAR(100) NOT NULL,
    ProductId VARCHAR(50) NOT NULL,
    ProductName NVARCHAR(255) NOT NULL,
    Status VARCHAR(20) NOT NULL CONSTRAINT DF_SerialItems_Status DEFAULT ('AVAILABLE'),
    OrderId VARCHAR(50) NULL,
    WarrantyMonths INT NOT NULL CONSTRAINT DF_SerialItems_Warranty DEFAULT (36),
    ActivationDate DATE NULL,
    ExpiryDate DATE NULL,
    CustomerName NVARCHAR(150) NULL,
    CustomerPhone VARCHAR(20) NULL,
    CONSTRAINT PK_SerialItems PRIMARY KEY (SerialNumber),
    CONSTRAINT FK_SerialItems_Products FOREIGN KEY (ProductId) REFERENCES Products(ProductId),
    CONSTRAINT FK_SerialItems_Orders FOREIGN KEY (OrderId) REFERENCES Orders(OrderId),
    CONSTRAINT CK_SerialItems_Status CHECK (Status IN ('AVAILABLE', 'RESERVED', 'SOLD', 'RMA')),
    CONSTRAINT CK_SerialItems_Warranty CHECK (WarrantyMonths BETWEEN 6 AND 120),
    CONSTRAINT CK_SerialItems_ValidDates CHECK (ExpiryDate IS NULL OR ActivationDate IS NULL OR ExpiryDate >= ActivationDate)
);
GO

-- =============================================================================
-- 7. BẢNG RMARECORDS (Lịch sử tiếp nhận bảo hành / sửa chữa / đổi lỗi theo Serial)
-- =============================================================================
CREATE TABLE RmaRecords (
    RmaId INT IDENTITY(1,1) NOT NULL,
    RmaTicketCode VARCHAR(50) NOT NULL,
    SerialNumber VARCHAR(100) NOT NULL,
    ReportDate DATE NOT NULL,
    IssueDescription NVARCHAR(300) NOT NULL,
    ResolutionAction NVARCHAR(300) NOT NULL,
    Status VARCHAR(30) NOT NULL CONSTRAINT DF_RmaRecords_Status DEFAULT ('RESOLVED'),
    CONSTRAINT PK_RmaRecords PRIMARY KEY (RmaId),
    CONSTRAINT UQ_RmaRecords_TicketCode UNIQUE (RmaTicketCode),
    CONSTRAINT FK_RmaRecords_SerialItems FOREIGN KEY (SerialNumber) REFERENCES SerialItems(SerialNumber),
    CONSTRAINT CK_RmaRecords_Status CHECK (Status IN ('RECEIVED', 'TESTING', 'REPLACED', 'RESOLVED'))
);
GO

-- =============================================================================
-- CHÈN DỮ LIỆU MẪU VẬT LÝ (>= 6 - 10 BẢN GHI VÀO MỖI BẢNG)
-- =============================================================================

-- 1. Dữ liệu bảng Categories (7 bản ghi)
INSERT INTO Categories (CategoryCode, CategoryName, DisplayOrder, Description) VALUES
('CPU', N'Bộ vi xử lý (CPU)', 1, N'Vi xử lý trung tâm Intel Core & AMD Ryzen'),
('MAINBOARD', N'Bo mạch chủ (Mainboard)', 2, N'Bo mạch chủ hỗ trợ socket LGA1700, AM4, AM5'),
('RAM', N'Bộ nhớ trong (RAM)', 3, N'Bộ nhớ RAM chuẩn DDR4 và DDR5'),
('VGA', N'Card màn hình (VGA)', 4, N'Card đồ họa rời NVIDIA GeForce & AMD Radeon'),
('STORAGE', N'Ổ cứng lưu trữ (SSD/HDD)', 5, N'Ổ cứng SSD NVMe PCIe cài Win và ổ lưu trữ mở rộng'),
('PSU', N'Nguồn máy tính (PSU)', 6, N'Bộ nguồn công suất thực chuẩn 80 Plus'),
('CASE', N'Vỏ máy tính (Case)', 7, N'Thùng máy hỗ trợ ATX, Micro-ATX, Mini-ITX');

-- 2. Dữ liệu bảng Products (10 bản ghi đại diện trải đều 7 danh mục)
INSERT INTO Products (ProductId, SkuCode, CategoryCode, ProductName, Price, StockQuantity, ImageUrl, IsActive) VALUES
('cpu-amd-7600x', 'SKU-CPU-7600X', 'CPU', N'AMD Ryzen 5 7600X (4.7GHz Boost 5.3GHz, 6C/12T, AM5)', 5490000, 14, 'https://images.unsplash.com/photo-1591799264318-7e6ef8ddb7ea?w=500', 1),
('cpu-intel-13400f', 'SKU-CPU-13400F', 'CPU', N'Intel Core i5-13400F (2.5GHz Turbo 4.6GHz, 10C/16T, LGA1700)', 4490000, 18, 'https://images.unsplash.com/photo-1555617981-dac3880eac6e?w=500', 1),
('mb-asus-b650', 'SKU-MB-B650TUF', 'MAINBOARD', N'ASUS TUF GAMING B650-PLUS WIFI (AM5, ATX, DDR5)', 4990000, 10, 'https://images.unsplash.com/photo-1518770660439-4636190af475?w=500', 1),
('mb-b760m-d4', 'SKU-MB-B760MD4', 'MAINBOARD', N'Gigabyte B760M GAMING PLUS WIFI DDR4 (LGA1700, mATX)', 2990000, 15, 'https://images.unsplash.com/photo-1518770660439-4636190af475?w=500', 1),
('ram-corsair-32g-d5', 'SKU-RAM-COR32D5', 'RAM', N'Corsair Vengeance RGB 32GB (2x16GB) DDR5 6000MHz', 3290000, 16, 'https://images.unsplash.com/photo-1562976540-1502c2145186?w=500', 1),
('ram-kng-16g-d4', 'SKU-RAM-KNG16D4', 'RAM', N'Kingston Fury Beast 16GB (2x8GB) DDR4 3200MHz', 950000, 22, 'https://images.unsplash.com/photo-1562976540-1502c2145186?w=500', 1),
('vga-rtx4070s-msi', 'SKU-VGA-4070SMSI', 'VGA', N'MSI GeForce RTX 4070 SUPER 12G GAMING X SLIM', 17690000, 8, 'https://images.unsplash.com/photo-1587202372775-e229f172b9d7?w=500', 1),
('vga-rtx4060-asus', 'SKU-VGA-4060ASUS', 'VGA', N'ASUS Dual GeForce RTX 4060 EVO OC 8GB GDDR6', 7990000, 12, 'https://images.unsplash.com/photo-1587202372775-e229f172b9d7?w=500', 1),
('ssd-sam-990pro-1tb', 'SKU-SSD-990P1T', 'STORAGE', N'SSD Samsung 990 PRO 1TB PCIe Gen 4.0 x4 NVMe M.2', 2690000, 20, 'https://images.unsplash.com/photo-1597872200969-2b65d56bd16b?w=500', 1),
('psu-corsair-750e', 'SKU-PSU-RM750E', 'PSU', N'Corsair RM750e 750W 80 Plus Gold ATX 3.0 PCIe 5.0', 2690000, 14, 'https://images.unsplash.com/photo-1587202372634-32705e3bf49c?w=500', 1),
('case-nzxt-h5', 'SKU-CASE-NZXTH5', 'CASE', N'NZXT H5 Flow RGB Black (Mid Tower, ATX/mATX/ITX)', 2390000, 11, 'https://images.unsplash.com/photo-1587202372775-e229f172b9d7?w=500', 1);

-- 3. Dữ liệu bảng HardwareSpecs (11 bản ghi tương ứng 1 - 1 với Products)
INSERT INTO HardwareSpecs (ProductId, Socket, Cores, Threads, RamType, RamSlots, FormFactor, CapacityGb, SpeedMhz, VramGb, LengthMm, MaxGpuLengthMm, SupportedMotherboards, TdpWatt, Wattage, Efficiency, HasIntegratedGpu, Capacity, ReadSpeed, InterfaceType) VALUES
('cpu-amd-7600x', 'AM5', 6, 12, 'DDR5', 0, NULL, 0, 0, 0, 0, 0, NULL, 105, 0, NULL, 1, NULL, NULL, NULL),
('cpu-intel-13400f', 'LGA1700', 10, 16, 'DDR4', 0, NULL, 0, 0, 0, 0, 0, NULL, 65, 0, NULL, 0, NULL, NULL, NULL),
('mb-asus-b650', 'AM5', 0, 0, 'DDR5', 4, 'ATX', 0, 0, 0, 0, 0, NULL, 35, 0, NULL, 0, NULL, NULL, NULL),
('mb-b760m-d4', 'LGA1700', 0, 0, 'DDR4', 4, 'Micro-ATX', 0, 0, 0, 0, 0, NULL, 30, 0, NULL, 0, NULL, NULL, NULL),
('ram-corsair-32g-d5', NULL, 0, 0, 'DDR5', 0, NULL, 32, 6000, 0, 0, 0, NULL, 15, 0, NULL, 0, NULL, NULL, NULL),
('ram-kng-16g-d4', NULL, 0, 0, 'DDR4', 0, NULL, 16, 3200, 0, 0, 0, NULL, 10, 0, NULL, 0, NULL, NULL, NULL),
('vga-rtx4070s-msi', NULL, 0, 0, NULL, 0, NULL, 0, 0, 12, 307, 0, NULL, 220, 0, NULL, 0, NULL, NULL, 'PCIe 4.0 x16'),
('vga-rtx4060-asus', NULL, 0, 0, NULL, 0, NULL, 0, 0, 8, 227, 0, NULL, 115, 0, NULL, 0, NULL, NULL, 'PCIe 4.0 x8'),
('ssd-sam-990pro-1tb', NULL, 0, 0, NULL, 0, 'M.2 2280', 1000, 0, 0, 0, 0, NULL, 8, 0, NULL, 0, '1TB NVMe', '7450 MB/s', 'PCIe Gen4 x4'),
('psu-corsair-750e', NULL, 0, 0, NULL, 0, 'ATX', 0, 0, 0, 0, 0, NULL, 0, 750, '80 Plus Gold', 0, NULL, NULL, NULL),
('case-nzxt-h5', NULL, 0, 0, NULL, 0, 'Mid-Tower', 0, 0, 0, 0, 365, 'ATX,Micro-ATX,Mini-ITX', 0, 0, NULL, 0, NULL, NULL, NULL);

-- 4. Dữ liệu bảng Orders (6 Hóa đơn mẫu bao phủ đầy đủ các trạng thái nghiệp vụ)
INSERT INTO Orders (OrderId, InvoiceNumber, CustomerName, Phone, Address, Status, CreatedAt, IsCustomBuild, TotalAmount, Technician, TestNotes) VALUES
('ORD-2026-001', 'HD-2026-0001', N'Trần Minh Hoàng', '0912345678', N'Số 3 Cầu Giấy, Đống Đa, Hà Nội', 'DELIVERED', '2026-11-20 09:30:00', 1, 39230000, N'Lê Văn Kiên (KCS-01)', N'Pass Cinebench R23 15200 pts (74 độ C), FurMark RTX 4070 Super 15 phút ổn định 66 độ C, XMP 6000MHz OK.'),
('ORD-2026-002', 'HD-2026-0002', N'Nguyễn Thu Trang', '0987654321', N'125 Nguyễn Trãi, Thanh Xuân, Hà Nội', 'ASSEMBLING_AND_TESTING', '2026-11-25 14:15:00', 1, 16420000, N'Nguyễn Tuấn Tú (KCS-02)', N'Đang lắp ráp hoàn thiện đi dây nguồn và cài đặt Windows 11 Pro test tải.'),
('ORD-2026-003', 'HD-2026-0003', N'Phạm Quốc Bảo', '0905112233', N'48 Giải Phóng, Hai Bà Trưng, Hà Nội', 'QC_PASSED', '2026-11-27 10:05:00', 1, 19110000, N'Lê Văn Kiên (KCS-01)', N'Đã test FurMark 20 phút max 64 độ C, SSD tốc độ đọc đạt 7410 MB/s, BIOS cập nhật bản mới nhất.'),
('ORD-2026-004', 'HD-2026-0004', N'Vũ Hải Nam', '0936889900', N'KĐT Mỹ Đình 1, Nam Từ Liêm, Hà Nội', 'SHIPPING', '2026-11-28 16:40:00', 0, 10680000, N'Nguyễn Tuấn Tú (KCS-02)', N'Đơn mua lẻ combo nâng cấp VGA + SSD, đã kiểm tra ngoại quan và dán tem niêm phong.'),
('ORD-2026-005', 'HD-2026-0005', N'Đặng Khánh Linh', '0978223344', N'89 Xuân Thủy, Cầu Giấy, Hà Nội', 'CONFIRMED', '2026-11-30 11:20:00', 1, 21500000, N'Chưa chỉ định', N''),
('ORD-2026-006', 'HD-2026-0006', N'Hoàng Đức Anh', '0944556677', N'210 Đội Cấn, Ba Đình, Hà Nội', 'PENDING', '2026-12-01 20:10:00', 1, 13470000, N'Chưa chỉ định', N'');

-- 5. Dữ liệu bảng OrderItems (11 dòng Chi tiết Hóa đơn)
INSERT INTO OrderItems (OrderId, ProductId, ItemName, UnitPrice, SerialNumber) VALUES
('ORD-2026-001', 'cpu-amd-7600x', N'AMD Ryzen 5 7600X', 5490000, '9JB5728V30192'),
('ORD-2026-001', 'mb-asus-b650', N'ASUS TUF GAMING B650-PLUS WIFI', 4990000, 'N9M0CX01928348A'),
('ORD-2026-001', 'ram-corsair-32g-d5', N'Corsair Vengeance RGB 32GB DDR5', 3290000, 'CMK32GX5M2B6000-881'),
('ORD-2026-001', 'vga-rtx4070s-msi', N'MSI GeForce RTX 4070 SUPER 12G', 17690000, '602-V513-090B2311004581'),
('ORD-2026-001', 'ssd-sam-990pro-1tb', N'SSD Samsung 990 PRO 1TB NVMe', 2690000, 'S6B1NS0W301928K'),
('ORD-2026-001', 'psu-corsair-750e', N'Corsair RM750e 750W 80 Plus Gold', 2690000, 'CP9020262NA-77120'),
('ORD-2026-001', 'case-nzxt-h5', N'NZXT H5 Flow RGB Black', 2390000, 'NZXT-H5F-20260019'),
('ORD-2026-002', 'cpu-intel-13400f', N'Intel Core i5-13400F', 4490000, 'L339H412-01928'),
('ORD-2026-002', 'mb-b760m-d4', N'Gigabyte B760M GAMING PLUS WIFI DDR4', 2990000, 'SN234501004812'),
('ORD-2026-003', 'vga-rtx4060-asus', N'ASUS Dual GeForce RTX 4060 EVO OC 8GB', 7990000, 'N8M0CX04928120B'),
('ORD-2026-004', 'ssd-sam-990pro-1tb', N'SSD Samsung 990 PRO 1TB NVMe', 2690000, 'S6B1NS0W882910M');

-- 6. Dữ liệu bảng SerialItems (10 bản ghi Serial ở các trạng thái SOLD, RESERVED, AVAILABLE)
INSERT INTO SerialItems (SerialNumber, ProductId, ProductName, Status, OrderId, WarrantyMonths, ActivationDate, ExpiryDate, CustomerName, CustomerPhone) VALUES
('9JB5728V30192', 'cpu-amd-7600x', N'AMD Ryzen 5 7600X', 'SOLD', 'ORD-2026-001', 36, '2026-11-20', '2029-11-20', N'Trần Minh Hoàng', '0912345678'),
('N9M0CX01928348A', 'mb-asus-b650', N'ASUS TUF GAMING B650-PLUS WIFI', 'SOLD', 'ORD-2026-001', 36, '2026-11-20', '2029-11-20', N'Trần Minh Hoàng', '0912345678'),
('602-V513-090B2311004581', 'vga-rtx4070s-msi', N'MSI GeForce RTX 4070 SUPER 12G', 'SOLD', 'ORD-2026-001', 36, '2026-11-20', '2029-11-20', N'Trần Minh Hoàng', '0912345678'),
('S6B1NS0W301928K', 'ssd-sam-990pro-1tb', N'SSD Samsung 990 PRO 1TB NVMe', 'SOLD', 'ORD-2026-001', 36, '2026-11-20', '2029-11-20', N'Trần Minh Hoàng', '0912345678'),
('CP9020262NA-77120', 'psu-corsair-750e', N'Corsair RM750e 750W 80 Plus Gold', 'SOLD', 'ORD-2026-001', 36, '2026-11-20', '2029-11-20', N'Trần Minh Hoàng', '0912345678'),
('L339H412-01928', 'cpu-intel-13400f', N'Intel Core i5-13400F', 'RESERVED', 'ORD-2026-002', 36, NULL, NULL, NULL, NULL),
('N8M0CX04928120B', 'vga-rtx4060-asus', N'ASUS Dual GeForce RTX 4060 EVO OC 8GB', 'RESERVED', 'ORD-2026-003', 36, NULL, NULL, NULL, NULL),
('9JC8831V40911', 'cpu-amd-7600x', N'AMD Ryzen 5 7600X', 'AVAILABLE', NULL, 36, NULL, NULL, NULL, NULL),
('L512H883920', 'cpu-intel-13400f', N'Intel Core i5-13400F', 'AVAILABLE', NULL, 36, NULL, NULL, NULL, NULL),
('N7M0CX551920', 'mb-asus-b650', N'ASUS TUF GAMING B650-PLUS WIFI', 'AVAILABLE', NULL, 36, NULL, NULL, NULL, NULL);

-- 7. Dữ liệu bảng RmaRecords (6 bản ghi lịch sử bảo hành / kiểm tra RMA)
INSERT INTO RmaRecords (RmaTicketCode, SerialNumber, ReportDate, IssueDescription, ResolutionAction, Status) VALUES
('RMA-2026-001', '602-V513-090B2311004581', '2026-11-22', N'Quạt tản nhiệt số 2 kêu nhẹ khi tải trên 85%', N'Vệ sinh cân chỉnh trục fan & cập nhật VBIOS MSI chính hãng', 'RESOLVED'),
('RMA-2026-002', 'N9M0CX01928348A', '2026-11-23', N'Chưa nhận đủ tốc độ EXPO 6000MHz ở khe A2', N'Flash BIOS phiên bản 3024 ổn định hoàn toàn RAM DDR5', 'RESOLVED'),
('RMA-2026-003', 'S6B1NS0W301928K', '2026-11-24', N'Khách yêu cầu kiểm tra sức khỏe NAND Flash định kỳ', N'Test Samsung Magician 100% Good, cập nhật Firmware mới', 'RESOLVED'),
('RMA-2026-004', '9JB5728V30192', '2026-11-25', N'Nhiệt độ boost cao khi render liên tục', N'Tối ưu PBO Curve Optimizer -20, giảm 9 độ C mát ổn định', 'RESOLVED'),
('RMA-2026-005', 'CP9020262NA-77120', '2026-11-26', N'Kiểm tra dây cáp 12VHPWR đi kèm nguồn ATX 3.0', N'Đo áp 12.08V chuẩn xác, thay dây cáp bọc dù mới miễn phí', 'REPLACED'),
('RMA-2026-006', 'N8M0CX04928120B', '2026-11-28', N'Kiểm tra cổng xuất hình DisplayPort 1.4a trước xuất kho', N'Test xuất 4K 144Hz ổn định qua cả 3 cổng DP', 'RESOLVED');
GO
