using System;
using System.Collections.Generic;
using System.Linq;
using PCZoneMVC.Models;

namespace PCZoneMVC.Services.Patterns
{
    /// <summary>
    /// Ngữ cảnh gom kết quả đánh giá xuyên suốt chuỗi Chain of Responsibility.
    /// </summary>
    public class CompatibilityEvaluationContext
    {
        public int TotalTdpWatt { get; set; } = 35;
        public int RecommendedPsuWatt { get; set; } = 450;
        public List<string> Errors { get; } = new();
        public List<string> Warnings { get; } = new();
        public List<string> PassedRules { get; } = new();
    }

    /// <summary>
    /// [DESIGN PATTERN: Chain of Responsibility - Handler trừu tượng]
    /// Mỗi mắt xích kiểm tra độc lập 1 quy tắc phần cứng và chuyển tiếp cho mắt xích kế tiếp.
    /// </summary>
    public abstract class HardwareRuleHandler
    {
        private HardwareRuleHandler? _nextHandler;

        public HardwareRuleHandler SetNext(HardwareRuleHandler nextHandler)
        {
            _nextHandler = nextHandler;
            return nextHandler;
        }

        public void Handle(BuildPartsSelection parts, CompatibilityEvaluationContext context)
        {
            EvaluateRule(parts, context);
            _nextHandler?.Handle(parts, context);
        }

        protected abstract void EvaluateRule(BuildPartsSelection parts, CompatibilityEvaluationContext context);
    }

    // 1. Chốt kiểm tra Socket CPU <-> Mainboard
    public class CpuMainboardSocketRuleHandler : HardwareRuleHandler
    {
        protected override void EvaluateRule(BuildPartsSelection parts, CompatibilityEvaluationContext ctx)
        {
            var cpu = parts.CPU;
            var mb = parts.MAINBOARD;
            if (cpu == null || mb == null) return;

            if (string.Equals(cpu.Specs.Socket, mb.Specs.Socket, StringComparison.OrdinalIgnoreCase))
            {
                ctx.PassedRules.Add($"Socket tương thích hoàn toàn: Cả CPU và Mainboard đều sử dụng socket [{cpu.Specs.Socket}].");
            }
            else
            {
                ctx.Errors.Add($"Xung đột Socket: CPU yêu cầu socket [{cpu.Specs.Socket}], nhưng Mainboard là socket [{mb.Specs.Socket}]. Không thể lắp ráp vật lý!");
            }
        }
    }

    // 2. Chốt kiểm tra Chuẩn RAM (DDR4/DDR5) & Số khe cắm vật lý
    public class MainboardRamRuleHandler : HardwareRuleHandler
    {
        protected override void EvaluateRule(BuildPartsSelection parts, CompatibilityEvaluationContext ctx)
        {
            var mb = parts.MAINBOARD;
            var ram = parts.RAM;
            if (mb == null || ram == null) return;

            if (string.Equals(mb.Specs.RamType, ram.Specs.RamType, StringComparison.OrdinalIgnoreCase))
            {
                ctx.PassedRules.Add($"Chuẩn bộ nhớ tương thích: Mainboard và RAM đều hỗ trợ chuẩn [{ram.Specs.RamType}].");
            }
            else
            {
                ctx.Errors.Add($"Không tương thích RAM: Mainboard chỉ nhận [{mb.Specs.RamType}], nhưng RAM được chọn là [{ram.Specs.RamType}]. Khe cắm khác nhau về chân pin!");
            }

            int ramQty = Math.Max(1, parts.RamQuantity);
            if (mb.Specs.RamSlots > 0 && ramQty > mb.Specs.RamSlots)
            {
                ctx.Errors.Add($"Vượt quá số khe cắm RAM: Bạn chọn {ramQty} thanh RAM, nhưng Mainboard [{mb.Name}] chỉ có {mb.Specs.RamSlots} khe cắm vật lý!");
            }
            else if (ramQty == 2)
            {
                ctx.PassedRules.Add($"Tối ưu Dual-Channel: Chạy 2 thanh RAM [{ram.Name}] kích hoạt chế độ Kênh Đôi (Dual Channel) tăng băng thông bộ nhớ lên gấp đôi.");
            }
            else if (ramQty == 4)
            {
                ctx.PassedRules.Add($"Dung lượng RAM tối đa: Cắm đủ 4 thanh RAM [{ram.Name}] cho trạm làm việc hiệu năng cao.");
            }
        }
    }

    // 3. Chốt kiểm tra Ổ cứng khởi động (SSD Boot cố định 1 ổ) & Ổ phụ mở rộng
    public class StorageBootRuleHandler : HardwareRuleHandler
    {
        protected override void EvaluateRule(BuildPartsSelection parts, CompatibilityEvaluationContext ctx)
        {
            if (parts.MAINBOARD != null && parts.STORAGE != null)
            {
                ctx.PassedRules.Add($"Ổ cứng khởi động (SSD Boot): Đã chọn 1 ổ SSD [{parts.STORAGE.Name}] làm ổ đĩa chính cài Windows & hệ điều hành.");
            }
            if (parts.STORAGE2 != null)
            {
                ctx.PassedRules.Add($"Ổ cứng phụ lưu trữ: Đã mở rộng thêm {Math.Max(1, parts.Storage2Quantity)} ổ [{parts.STORAGE2.Name}] để chứa dữ liệu, game và project.");
            }
        }
    }

    // 4. Chốt kiểm tra Kích thước Mainboard (Form Factor) vs Vỏ Case
    public class CaseFormFactorRuleHandler : HardwareRuleHandler
    {
        protected override void EvaluateRule(BuildPartsSelection parts, CompatibilityEvaluationContext ctx)
        {
            var mb = parts.MAINBOARD;
            var pcCase = parts.CASE;
            if (mb == null || pcCase == null) return;

            var supportedForms = pcCase.Specs.SupportedMotherboards ?? new List<string>();
            bool formMatch = supportedForms.Any(f => string.Equals(f, mb.Specs.FormFactor, StringComparison.OrdinalIgnoreCase));

            if (formMatch)
            {
                ctx.PassedRules.Add($"Kích thước Bo mạch & Vỏ Case: Case [{pcCase.Name}] hỗ trợ chuẩn [{mb.Specs.FormFactor}]. Lắp đặt vừa vặn chân ốc.");
            }
            else
            {
                ctx.Errors.Add($"Lỗi kích thước Case: Vỏ case [{pcCase.Name}] chỉ hỗ trợ ({string.Join(", ", supportedForms)}), không thể chứa bo mạch kích cỡ [{mb.Specs.FormFactor}]!");
            }
        }
    }

    // 5. Chốt kiểm tra Chiều dài vật lý Card đồ họa VGA vs Khoang Case
    public class GpuClearanceRuleHandler : HardwareRuleHandler
    {
        protected override void EvaluateRule(BuildPartsSelection parts, CompatibilityEvaluationContext ctx)
        {
            var vga = parts.VGA;
            var pcCase = parts.CASE;
            if (vga == null || pcCase == null || pcCase.Specs.MaxGpuLengthMm <= 0 || vga.Specs.LengthMm <= 0) return;

            if (vga.Specs.LengthMm <= pcCase.Specs.MaxGpuLengthMm)
            {
                int clearance = pcCase.Specs.MaxGpuLengthMm - vga.Specs.LengthMm;
                ctx.PassedRules.Add($"Không gian lắp VGA: Chiều dài card {vga.Specs.LengthMm}mm vừa vặn trong khoang case (tối đa {pcCase.Specs.MaxGpuLengthMm}mm, dư {clearance}mm).");
            }
            else
            {
                ctx.Errors.Add($"Card đồ họa quá dài: VGA dài {vga.Specs.LengthMm}mm, vượt quá giới hạn lắp đặt của Case ({pcCase.Specs.MaxGpuLengthMm}mm)!");
            }
        }
    }

    // 6. Chốt kiểm tra Cổng xuất hình (CPU không có iGPU và chưa có VGA rời)
    public class DisplayOutputRuleHandler : HardwareRuleHandler
    {
        protected override void EvaluateRule(BuildPartsSelection parts, CompatibilityEvaluationContext ctx)
        {
            if (parts.CPU != null && parts.VGA == null && !parts.CPU.Specs.HasIntegratedGpu)
            {
                ctx.Warnings.Add($"Cảnh báo xuất hình: CPU [{parts.CPU.Name}] không tích hợp card đồ họa (No iGPU) và bạn chưa chọn VGA rời. Máy sẽ không thể xuất tín hiệu ra màn hình!");
            }
        }
    }

    // 7. Chốt kiểm tra Công suất tiêu thụ TDP & Bộ nguồn PSU (+30% biên an toàn)
    public class PsuCapacityRuleHandler : HardwareRuleHandler
    {
        protected override void EvaluateRule(BuildPartsSelection parts, CompatibilityEvaluationContext ctx)
        {
            var psu = parts.PSU;
            if (psu == null) return;

            int psuWatt = psu.Specs.Wattage;
            if (psuWatt >= ctx.RecommendedPsuWatt)
            {
                ctx.PassedRules.Add($"Bộ nguồn (PSU) đạt chuẩn: {psuWatt}W đáp ứng tốt công suất khuyến nghị ({ctx.RecommendedPsuWatt}W với biên an toàn 30%).");
            }
            else if (psuWatt >= ctx.TotalTdpWatt)
            {
                ctx.Warnings.Add($"Nguồn sát tải: Nguồn {psuWatt}W đủ chạy ({ctx.TotalTdpWatt}W tiêu thụ), nhưng dưới mức khuyến nghị an toàn ({ctx.RecommendedPsuWatt}W). Có thể sập nguồn khi tải nặng đột ngột!");
            }
            else
            {
                ctx.Errors.Add($"Nguồn quá yếu: Cấu hình tiêu thụ ước tính {ctx.TotalTdpWatt}W, nguồn bạn chọn chỉ có {psuWatt}W. Nguy cơ cháy nổ hoặc không thể khởi động!");
            }
        }
    }
}
