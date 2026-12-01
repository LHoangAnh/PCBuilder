using System.Linq;
using PCZoneMVC.Models;
using PCZoneMVC.Services.Patterns;

namespace PCZoneMVC.Services
{
    public interface IOrderStateMachine
    {
        (bool IsAllowed, string Message) CanTransition(string currentStatus, string targetStatus);
        (bool IsValid, string Message) ValidateQcRequirements(Order order);
    }

    /// <summary>
    /// Ủy quyền xử lý chuyển trạng thái sang đối tượng IOrderState đa hình (State Pattern).
    /// </summary>
    public class OrderStateMachine : IOrderStateMachine
    {
        public (bool IsAllowed, string Message) CanTransition(string currentStatus, string targetStatus)
        {
            var state = OrderStateContext.ResolveState(currentStatus);
            if (!state.AllowedTargets.Contains(targetStatus))
            {
                return (false, $"Chuyển trạng thái bất hợp lệ! Không thể chuyển từ [{state.DisplayName}] sang [{OrderStatus.GetLabel(targetStatus)}].");
            }
            return (true, "Hợp lệ");
        }

        public (bool IsValid, string Message) ValidateQcRequirements(Order order)
        {
            var assemblingState = new AssemblingAndTestingState();
            return assemblingState.ValidateTransition(order, OrderStatus.QC_PASSED);
        }
    }
}
