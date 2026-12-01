# PCZone - Hệ Thống Bán Linh Kiện PC & Build Cấu Hình Tự Động (ASP.NET Core MVC)
> **Dự án Bài tập lớn Môn: Đặc tả Phần mềm (Software Requirements Specification - SRS)**
> **Kiến trúc: ASP.NET Core MVC (Model - View - Controller / C#)**

---

## 1. Giới thiệu dự án
Hệ thống **PCZone** là ứng dụng Web thương mại điện tử chuyên biệt cho ngành hàng phần cứng máy tính và giải pháp tự động xây dựng cấu hình (Custom PC Auto-Builder) được phát triển theo mô hình **ASP.NET Core MVC chuẩn mực**.

Dự án hiện thực hóa trọn vẹn các yêu cầu đặc tả nghiệp vụ phần mềm (Business Rules):
- **Ma trận tương thích phần cứng đa chiều (Compatibility Matrix)**: Tự động kiểm tra CPU Socket vs Mainboard Socket, Chuẩn RAM DDR4/DDR5, Kích thước Mainboard vs Vỏ Case, Chiều dài VGA vs Khoang chứa GPU.
- **Tính toán công suất nguồn (PSU Power Engine)**: Tự động tính tổng TDP hệ thống theo thời gian thực và cộng thêm biên an toàn 30% theo tiêu chuẩn ATX 3.0.
- **Quản lý vòng đời phần cứng theo Serial Number độc lập (Hardware Serial Inventory & RMA)**: Từng linh kiện xuất kho đều gắn Serial Number riêng biệt để theo dõi bảo hành và lịch sử đổi trả độc lập thay vì theo cả đơn hàng.
- **Máy trạng thái đơn hàng (Order State Machine)**: Kiểm soát chặt chẽ chu trình chuyển đổi: `Chờ xác nhận` ➜ `Đang lắp ráp & Stress-test` ➜ `KCS Đạt chuẩn (Bắt buộc gán Serial & Nhập biên bản test)` ➜ `Đóng gói niêm phong` ➜ `Giao hàng` ➜ `Kích hoạt bảo hành`.

---

## 2. Kiến trúc Thư mục ASP.NET Core MVC
```text
D:\Study\DacTa\Code\
│
├── PCZoneMVC.csproj            # File cấu hình dự án .NET
├── Program.cs                  # Điểm khởi đầu cấu hình Dependency Injection & Pipeline
├── run.bat                     # File kích hoạt 1-click chạy máy chủ và mở trình duyệt
├── README.md                   # Hướng dẫn dự án
├── BaoCao_DacTa_HeThong_PCBuilder.docx  # File báo cáo đặc tả chi tiết (chuẩn IEEE 830)
│
├── Models/                     # [M - Model] Lớp mô hình dữ liệu
│   ├── Product.cs              # Định nghĩa linh kiện & HardwareSpecs (Socket, RAM, TDP...)
│   ├── Order.cs                # Đơn hàng, OrderItem, SerialItem, RmaRecord, OrderStatus
│   └── CompatibilityResult.cs  # Kết quả kiểm tra tương thích & Request Models
│
├── Services/                   # Tầng Nghiệp vụ cốt lõi (Business Logic Layer)
│   ├── ICompatibilityEngine.cs # Engine kiểm tra tương thích phần cứng & tính TDP
│   ├── IOrderStateMachine.cs   # State Machine kiểm soát trạng thái đơn hàng & nghiệm thu KCS
│   ├── IWarrantyService.cs     # Quản lý kho Serial Number & tra cứu RMA bảo hành
│   └── InMemoryDataStore.cs    # CSDL mẫu linh kiện, đơn hàng và kho serial
│
├── Controllers/                # [C - Controller] Điều hướng nghiệp vụ và API
│   ├── BuilderController.cs    # Điều khiển công cụ Smart PC Builder & Lọc tương thích
│   ├── ProductsController.cs   # Điều khiển danh mục linh kiện & thông số kỹ thuật
│   ├── OrdersController.cs     # Điều khiển luồng trạng thái đơn hàng & bàn làm việc Kỹ thuật
│   └── WarrantyController.cs   # Điều khiển tra cứu bảo hành theo mã Serial Number
│
└── Views/                      # [V - View] Giao diện người dùng Razor View (.cshtml)
    ├── Shared/_Layout.cshtml   # Layout chuẩn (Navbar, Footer, Tailwind CSS, FontAwesome)
    ├── Builder/Index.cshtml    # Giao diện PC Builder tương tác thời gian thực
    ├── Products/Index.cshtml   # Danh mục linh kiện theo dạng lưới card
    ├── Orders/Index.cshtml     # Bảng danh sách đơn hàng & trạng thái
    ├── Orders/Details.cshtml   # Chi tiết đơn hàng, gán mã Serial & biên bản test KCS
    └── Warranty/Index.cshtml   # Cổng tra cứu bảo hành điện tử theo Serial
```

---

## 3. Cách khởi chạy dự án (1-Click Run)

### Cách 1: Chạy bằng file `run.bat`
- Nhấp đúp vào file `run.bat` tại thư mục `D:\Study\DacTa\Code\run.bat`.
- Hệ thống sẽ tự động khởi động server và mở trình duyệt tại: `http://localhost:5185`.

### Cách 2: Chạy bằng dòng lệnh Terminal
```powershell
cd D:\Study\DacTa\Code
dotnet run --launch-profile "http"
```
Truy cập: `http://localhost:5185`

---

## 4. Các tính năng cốt lõi Demo cho môn Đặc tả Phần mềm
1. **Trang PC Builder Tự Động (`/Builder`)**:
   - Chọn linh kiện từng bước (CPU, Mainboard, RAM, VGA, SSD, Nguồn, Case).
   - Khi chọn CPU AM5 -> Mainboard tự động lọc chỉ hiển thị Mainboard AM5.
   - Khi chọn Mainboard DDR5 -> RAM tự động lọc chỉ hiển thị RAM DDR5.
   - Thước đo công suất (Wattage Meter) cập nhật liên tục tổng TDP và cảnh báo nguồn yếu.
   - Hộp kiểm tra chẩn đoán hiển thị danh sách các Business Rules đã thỏa mãn hoặc các xung đột phát hiện.
2. **Trang Quản Lý Đơn Hàng & Kỹ Thuật (`/Orders`)**:
   - Theo dõi luồng trạng thái đơn hàng theo đúng State Machine.
   - Kỹ thuật viên tiếp nhận lắp ráp, nhập biên bản test nhiệt độ FurMark / Cinebench.
   - Quét / gán mã Serial Number cho từng linh kiện.
   - Ràng buộc nghiệp vụ: Không thể KCS Đạt chuẩn nếu thiếu mã Serial hoặc chưa nhập biên bản test.
3. **Trang Tra Cứu Bảo Hành Theo Mã Serial (`/Warranty`)**:
   - Nhập mã Serial bất kỳ để tra cứu thời hạn bảo hành còn lại, chủ sở hữu, đơn vị xuất bán và lịch sử sửa chữa/đổi trả linh kiện.
