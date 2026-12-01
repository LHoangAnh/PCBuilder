using System;
using System.Collections.Generic;
using System.Linq;
using PCZoneMVC.Models;

namespace PCZoneMVC.Services.Patterns
{
    /// <summary>
    /// [DESIGN PATTERN: State Pattern - Giao diện trạng thái đơn hàng đa hình]
    /// Mỗi trạng thái tự đóng gói danh sách trạng thái đích hợp lệ và điều kiện nghiệp vụ riêng.
    /// </summary>
    public interface IOrderState
    {
        string StatusCode { get; }
        string DisplayName { get; }
        IReadOnlyCollection<string> AllowedTargets { get; }
        (bool IsAllowed, string Message) ValidateTransition(Order order, string targetStatus);
    }

    public abstract class OrderStateBase : IOrderState
    {
        public abstract string StatusCode { get; }
        public string DisplayName => OrderStatus.GetLabel(StatusCode);
        public abstract IReadOnlyCollection<string> AllowedTargets { get; }

        public virtual (bool IsAllowed, string Message) ValidateTransition(Order order, string targetStatus)
        {
            if (!AllowedTargets.Contains(targetStatus))
            {
                return (false, $"Chuyển trạng thái bất hợp lệ! Không thể chuyển từ [{DisplayName}] sang [{OrderStatus.GetLabel(targetStatus)}].");
            }
            return CheckExtraGuardRules(order, targetStatus);
        }

        protected virtual (bool IsAllowed, string Message) CheckExtraGuardRules(Order order, string targetStatus)
        {
            return (true, "Hợp lệ");
        }
    }

    public class PendingOrderState : OrderStateBase
    {
        public override string StatusCode => OrderStatus.PENDING;
        public override IReadOnlyCollection<string> AllowedTargets { get; } =
            new[] { OrderStatus.CONFIRMED, OrderStatus.CANCELLED };
    }

    public class ConfirmedOrderState : OrderStateBase
    {
        public override string StatusCode => OrderStatus.CONFIRMED;
        public override IReadOnlyCollection<string> AllowedTargets { get; } =
            new[] { OrderStatus.ASSEMBLING_AND_TESTING, OrderStatus.PACKAGING, OrderStatus.CANCELLED };
    }

    /// <summary>
    /// Trạng thái Lắp ráp & Stress-test: Đóng gói chặt chẽ ràng buộc KCS (100% Serial + Ghi chú >= 10 ký tự).
    /// </summary>
    public class AssemblingAndTestingState : OrderStateBase
    {
        public override string StatusCode => OrderStatus.ASSEMBLING_AND_TESTING;
        public override IReadOnlyCollection<string> AllowedTargets { get; } =
            new[] { OrderStatus.QC_PASSED, OrderStatus.CANCELLED };

        protected override (bool IsAllowed, string Message) CheckExtraGuardRules(Order order, string targetStatus)
        {
            if (targetStatus != OrderStatus.QC_PASSED)
                return (true, "Hợp lệ");

            if (string.IsNullOrWhiteSpace(order.TestNotes) || order.TestNotes.Trim().Length < 10)
            {
                return (false, "Yêu cầu nghiệp vụ KCS: Kỹ thuật viên phải nhập biên bản kiểm thử Stress-test / Benchmark tối thiểu 10 ký tự!");
            }

            var missing = order.Items.Where(i => string.IsNullOrWhiteSpace(i.Serial)).Select(i => i.Name).ToList();
            if (missing.Any())
            {
                return (false, $"Chưa hoàn tất Serial: Vui lòng quét/gán mã Serial cho: {string.Join(", ", missing)} trước khi KCS Đạt chuẩn!");
            }

            return (true, "Đạt chuẩn kiểm định KCS và hoàn tất định danh Serial.");
        }
    }

    public class QcPassedOrderState : OrderStateBase
    {
        public override string StatusCode => OrderStatus.QC_PASSED;
        public override IReadOnlyCollection<string> AllowedTargets { get; } =
            new[] { OrderStatus.PACKAGING };
    }

    public class PackagingOrderState : OrderStateBase
    {
        public override string StatusCode => OrderStatus.PACKAGING;
        public override IReadOnlyCollection<string> AllowedTargets { get; } =
            new[] { OrderStatus.SHIPPING };
    }

    public class ShippingOrderState : OrderStateBase
    {
        public override string StatusCode => OrderStatus.SHIPPING;
        public override IReadOnlyCollection<string> AllowedTargets { get; } =
            new[] { OrderStatus.DELIVERED, OrderStatus.RMA_PROCESSING };
    }

    public class DeliveredOrderState : OrderStateBase
    {
        public override string StatusCode => OrderStatus.DELIVERED;
        public override IReadOnlyCollection<string> AllowedTargets { get; } =
            new[] { OrderStatus.RMA_PROCESSING };
    }

    public class RmaProcessingOrderState : OrderStateBase
    {
        public override string StatusCode => OrderStatus.RMA_PROCESSING;
        public override IReadOnlyCollection<string> AllowedTargets { get; } =
            new[] { OrderStatus.DELIVERED, OrderStatus.CANCELLED };
    }

    public class CancelledOrderState : OrderStateBase
    {
        public override string StatusCode => OrderStatus.CANCELLED;
        public override IReadOnlyCollection<string> AllowedTargets { get; } = Array.Empty<string>();
    }

    /// <summary>
    /// [DESIGN PATTERN: State Pattern - OrderStateContext]
    /// Ánh xạ trạng thái hiện tại của Order sang đối tượng IOrderState tương ứng.
    /// </summary>
    public class OrderStateContext
    {
        private static readonly Dictionary<string, IOrderState> StatesRegistry = new(StringComparer.OrdinalIgnoreCase)
        {
            [OrderStatus.PENDING] = new PendingOrderState(),
            [OrderStatus.CONFIRMED] = new ConfirmedOrderState(),
            [OrderStatus.ASSEMBLING_AND_TESTING] = new AssemblingAndTestingState(),
            [OrderStatus.QC_PASSED] = new QcPassedOrderState(),
            [OrderStatus.PACKAGING] = new PackagingOrderState(),
            [OrderStatus.SHIPPING] = new ShippingOrderState(),
            [OrderStatus.DELIVERED] = new DeliveredOrderState(),
            [OrderStatus.RMA_PROCESSING] = new RmaProcessingOrderState(),
            [OrderStatus.CANCELLED] = new CancelledOrderState()
        };

        private readonly Order _order;
        public IOrderState CurrentState { get; private set; }

        public OrderStateContext(Order order)
        {
            _order = order;
            CurrentState = ResolveState(order.Status);
        }

        public static IOrderState ResolveState(string status)
        {
            if (StatesRegistry.TryGetValue(status ?? OrderStatus.PENDING, out var state))
                return state;
            return StatesRegistry[OrderStatus.PENDING];
        }

        public (bool IsAllowed, string Message) TransitionTo(string targetStatus, string? technician = null, string? testNotes = null)
        {
            if (!string.IsNullOrWhiteSpace(technician)) _order.Technician = technician;
            if (!string.IsNullOrWhiteSpace(testNotes)) _order.TestNotes = testNotes;

            var validation = CurrentState.ValidateTransition(_order, targetStatus);
            if (!validation.IsAllowed)
                return validation;

            _order.Status = targetStatus;
            CurrentState = ResolveState(targetStatus);
            return (true, $"Đã chuyển sang trạng thái [{CurrentState.DisplayName}].");
        }
    }
}
