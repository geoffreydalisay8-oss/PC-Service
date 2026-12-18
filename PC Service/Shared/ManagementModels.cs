using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PCServicesSystem
{

    public class TechnicianItem { public int UserId { get; set; } public string FullName { get; set; } }

    public class AssignTechnicianData { public int ServiceRequestId { get; set; } public int TechnicianId { get; set; } public string Remarks { get; set; } }


    public class CreateInventoryItemData
    {
        public string ItemName { get; set; }
        public string Description { get; set; }
        public string Category { get; set; }
        public string SKU { get; set; }
        public string ItemType { get; set; }
        public int QuantityInStock { get; set; }
        public int ReorderLevel { get; set; }
        public decimal UnitPrice { get; set; }
        public bool IsActive { get; set; }
    }


    public class CreateInventoryTransactionData
    {
        public int InventoryItemId { get; set; }
        public int PerformedByUserId { get; set; }
        public int? ServiceRequestId { get; set; }
        public string TransactionType { get; set; }
        public int Quantity { get; set; }
        public string Remarks { get; set; }
    }


    public class LoyaltyTransactionData
    {
        public int CustomerLoyaltyId { get; set; }
        public int PerformedByUserId { get; set; }
        public int Points { get; set; }
        public string TransactionType { get; set; }
        public string AdjustmentDirection { get; set; }
        public string Description { get; set; }
    }


    public class InventoryItem
    {
        public int InventoryItemId { get; set; }
        public string ItemName { get; set; }
        public string Description { get; set; }
        public string Category { get; set; }
        public string SKU { get; set; }
        public string ItemType { get; set; }
        public int QuantityInStock { get; set; }
        public int AvailableQuantity { get; set; }
        public int BorrowedQuantity { get; set; }
        public int DamagedOrMissingQuantity { get; set; }
        public int ReorderLevel { get; set; }
        public decimal UnitPrice { get; set; }
        public bool IsActive { get; set; }
    }


    public class CustomerLoyaltyItem
    {
        public int CustomerLoyaltyId { get; set; }
        public int CustomerId { get; set; }
        public string CustomerName { get; set; }
        public int PointsBalance { get; set; }
        public string MembershipLevel { get; set; }
        public DateTime EnrollmentDate { get; set; }
    }


    public class ServiceSummary
    {
        public List<StatusCountRow> StatusCounts { get; set; }
        public List<ServiceHistoryItem> RecentHistory { get; set; }
    }

    public class StatusCountRow
    {
        public string Status { get; set; }
        public int Count { get; set; }
    }


    public class ServiceHistoryItem
    {
        public int ServiceHistoryId { get; set; }
        public int ServiceRequestId { get; set; }
        public string Description { get; set; }
        public DateTime PerformedDate { get; set; }
        public string TechnicianName { get; set; }
        public string RequestNumber { get; set; }
        public string CustomerName { get; set; }
        public string Device { get; set; }
        public string SerialNumber { get; set; }
        public string Status { get; set; }
        public decimal ServiceCost { get; set; }
        public string Remarks { get; set; }
    }


    public class TechnicianAssignmentItem
    {
        public int TechnicianAssignmentId { get; set; }
        public int ServiceRequestId { get; set; }
        public int TechnicianId { get; set; }
        public string TechnicianName { get; set; }
        public string RequestNumber { get; set; }
        public string CustomerName { get; set; }
        public string DeviceType { get; set; }
        public string DeviceBrand { get; set; }
        public string DeviceModel { get; set; }
        public string ProblemDescription { get; set; }
        public string Status { get; set; }
        public DateTime? ExpectedCompletionDate { get; set; }
        public DateTime AssignedDate { get; set; }
        public string Remarks { get; set; }
    }

    public class EquipmentLoanItem
    {
        public int EquipmentLoanId { get; set; }
        public int InventoryItemId { get; set; }
        public string ItemName { get; set; }
        public int BorrowerUserId { get; set; }
        public string BorrowerName { get; set; }
        public int? ServiceRequestId { get; set; }
        public string RequestNumber { get; set; }
        public int Quantity { get; set; }
        public string Status { get; set; }
        public DateTime CheckedOutAt { get; set; }
        public DateTime? ClosedAt { get; set; }
        public string Remarks { get; set; }
    }

    public class CheckoutEquipmentData
    {
        public int InventoryItemId { get; set; }
        public int BorrowerUserId { get; set; }
        public int? ServiceRequestId { get; set; }
        public int Quantity { get; set; }
        public string Remarks { get; set; }
    }

    public class CloseEquipmentLoanData
    {
        public string Status { get; set; }
        public string Remarks { get; set; }
    }

    public class RoleItem
{ public int RoleId { get; set; } public string RoleName { get; set; } }

    public class CreateUserData { public string FullName { get; set; } public string Username { get; set; } public string Password { get; set; } public string Email { get; set; } public int RoleId { get; set; } public int? BranchId { get; set; } public bool IsActive { get; set; } }

    public class UpdateUserData { public string FullName { get; set; } public string Username { get; set; } public string Password { get; set; } public string Email { get; set; } public int RoleId { get; set; } public int? BranchId { get; set; } }

    public class ResetUserPasswordData { public string Password { get; set; } }

    public class SetUserActiveData { public bool IsActive { get; set; } public string Reason { get; set; } }


    public class ServiceTypeItem { public int ServiceTypeId { get; set; } public string ServiceName { get; set; } public string Description { get; set; } public decimal ServiceFee { get; set; } public bool IsActive { get; set; } }

    public class BranchItem { public int BranchId { get; set; } public string BranchName { get; set; } public string Address { get; set; } public string ContactNumber { get; set; } public bool IsActive { get; set; } }

    public class SubscriptionItem { public int SubscriptionId { get; set; } public string PlanName { get; set; } public decimal Price { get; set; } public DateTime StartDate { get; set; } public DateTime EndDate { get; set; } public string Status { get; set; } }

    public class TermsItem { public int TermsAndConditionId { get; set; } public string Title { get; set; } public string Content { get; set; } public int Version { get; set; } public bool IsActive { get; set; } public DateTime EffectiveDate { get; set; } }

    public class PaymentItem { public int PaymentId { get; set; } public int ServiceRequestId { get; set; } public string RequestNumber { get; set; } public string CustomerName { get; set; } public string BranchName { get; set; } public decimal AmountDue { get; set; } public decimal Amount { get; set; } public string PaymentMethod { get; set; } public string PaymentStatus { get; set; } public DateTime? PaymentDate { get; set; } public string ReferenceNumber { get; set; } public string Remarks { get; set; } }

    public class PaymentRequestItem
    {
        public int ServiceRequestId { get; set; }
        public string RequestNumber { get; set; }
        public string CustomerName { get; set; }
        public decimal TotalCost { get; set; }
        public decimal PaidAmount { get; set; }
        public decimal BalanceDue { get; set; }
        public string DisplayName { get { return RequestNumber + " - " + CustomerName; } }
    }

    public class OperatorLookup { public int UserId { get; set; } public string FullName { get; set; } }

    public class CreatePaymentItem { public int ServiceRequestId { get; set; } public int RecordedByUserId { get; set; } public decimal Amount { get; set; } public string PaymentMethod { get; set; } public string PaymentStatus { get; set; } public string ReferenceNumber { get; set; } public string Remarks { get; set; } public int? PromotionId { get; set; } }

    public class PromotionItem
    {
        public int PromotionId { get; set; }
        public string PromoName { get; set; }
        public string DiscountType { get; set; }
        public decimal DiscountValue { get; set; }
        public string TargetGroup { get; set; }
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public bool IsActive { get; set; }
        public string Notes { get; set; }
        public string ApprovalStatus { get; set; }
        public string ReasonCategory { get; set; }
        public string RejectionReason { get; set; }
        public string ProposedByName { get; set; }
        public string ReviewedByName { get; set; }
        public DateTime? ReviewedAtUtc { get; set; }
        public DateTime? CreatedAtUtc { get; set; }

        public string DiscountDisplay
        {
            get
            {
                return DiscountValue.ToString("0.#") + "% off";
            }
        }

        public string DropdownLabel
        {
            get
            {
                if (PromotionId <= 0) return "No promotion";
                return string.Format("{0} ({1} — {2})", PromoName, DiscountDisplay, TargetGroup);
            }
        }
    }

    public class SalesReport { public decimal TotalSales { get; set; } public int TransactionCount { get; set; } public List<SalesMethodRow> ByPaymentMethod { get; set; } public List<SalesTrendRow> DailySales { get; set; } }

    public class SalesTrendRow { public DateTime Date { get; set; } public decimal Amount { get; set; } }

    public class SalesMethodRow { public string PaymentMethod { get; set; } public int Transactions { get; set; } public decimal Amount { get; set; } }

    public sealed class AdminRevenueChartsDto
    {
        public List<KpiChartPointDto> SalesByDeviceCategory { get; set; } = new List<KpiChartPointDto>();
        public List<KpiChartPointDto> ServicesByRevenue { get; set; } = new List<KpiChartPointDto>();
        public List<KpiChartPointDto> PromoVsRegular { get; set; } = new List<KpiChartPointDto>();
        public List<KpiChartPointDto> SalesByDeviceBrand { get; set; } = new List<KpiChartPointDto>();
    }

    public sealed class KpiDrilldownDto
    {
        public string KpiKey { get; set; }
        public string KpiTitle { get; set; }
        public string PeriodLabel { get; set; }
        public string BranchLabel { get; set; }
        public string Description { get; set; }
        public string RepeatDefinition { get; set; }
        public string RowActionType { get; set; }
        public bool SupportsInactivityFilter { get; set; }
        public List<KpiMetricDto> SummaryMetrics { get; set; } = new List<KpiMetricDto>();
        public KpiChartBlockDto PrimaryChart { get; set; }
        public KpiChartBlockDto SecondaryChart { get; set; }
        public KpiChartBlockDto TertiaryChart { get; set; }
        public List<string> Columns { get; set; } = new List<string>();
        public List<KpiTableRowDto> Rows { get; set; } = new List<KpiTableRowDto>();
    }

    public sealed class KpiMetricDto
    {
        public string Label { get; set; }
        public string Value { get; set; }
        public string ChangeText { get; set; }
        public string ChangeDirection { get; set; }
    }

    public sealed class KpiChartBlockDto
    {
        public string Title { get; set; }
        public string Subtitle { get; set; }
        public string Kind { get; set; }
        public bool FormatAsCurrency { get; set; }
        public List<KpiChartPointDto> Points { get; set; } = new List<KpiChartPointDto>();
    }

    public sealed class KpiChartPointDto
    {
        public string Key { get; set; }
        public string Label { get; set; }
        public decimal Value { get; set; }
    }

    public sealed class KpiTableRowDto
    {
        public int EntityId { get; set; }
        public int DaysSinceLastOrder { get; set; }
        public string Col1 { get; set; }
        public string Col2 { get; set; }
        public string Col3 { get; set; }
        public string Col4 { get; set; }
        public string Col5 { get; set; }
        public string Col6 { get; set; }
        public string Col7 { get; set; }
        public string Col8 { get; set; }
    }

    public sealed class RetentionActionDto
    {
        public int RetentionActionId { get; set; }
        public string RetentionTitle { get; set; }
        public string KpiKey { get; set; }
        public string KpiTitle { get; set; }
        public string ChartName { get; set; }
        public string MetricValue { get; set; }
        public string TargetMetric { get; set; }
        public string ReportingPeriod { get; set; }
        public int? BranchId { get; set; }
        public string BranchName { get; set; }
        public string Reason { get; set; }
        public string ActionPlan { get; set; }
        public string Status { get; set; }
        public string OutcomeNotes { get; set; }
        public int? CreatedByUserId { get; set; }
        public string CreatedByName { get; set; }
        public DateTime CreatedAtUtc { get; set; }
        public DateTime UpdatedAtUtc { get; set; }
    }

    public class UserItem { public int UserId { get; set; } public string FullName { get; set; } public string Username { get; set; } public string Email { get; set; } public int RoleId { get; set; } public int? BranchId { get; set; } public string RoleName { get; set; } public string BranchName { get; set; } public bool IsActive { get; set; } }

    public class CustomerDeviceItem
    {
        public int DeviceId { get; set; }
        public int CustomerId { get; set; }
        public string DeviceType { get; set; }
        public string Brand { get; set; }
        public string Model { get; set; }
        public string SerialNumber { get; set; }
        public string DisplayLabel
        {
            get
            {
                var baseName = (DeviceType + " - " + Brand + " " + Model).Trim();
                return string.IsNullOrWhiteSpace(SerialNumber) ? baseName : baseName + " (SN: " + SerialNumber + ")";
            }
        }
    }

    public class ServiceRequestDetailItem
    {
        public int ServiceRequestId { get; set; }
        public string RequestNumber { get; set; }
        public int CustomerId { get; set; }
        public string CustomerName { get; set; }
        public string CustomerContactNumber { get; set; }
        public string CustomerEmail { get; set; }
        public int DeviceId { get; set; }
        public string DeviceType { get; set; }
        public string DeviceBrand { get; set; }
        public string DeviceModel { get; set; }
        public string SerialNumber { get; set; }
        public int? BranchId { get; set; }
        public string BranchName { get; set; }
        public string CreatedByUserName { get; set; }
        public string ProblemDescription { get; set; }
        public string Status { get; set; }
        public DateTime RequestDate { get; set; }
        public DateTime? ExpectedCompletionDate { get; set; }
        public DateTime? ActualCompletionDate { get; set; }
        public decimal EstimatedCost { get; set; }
        public decimal? FinalCost { get; set; }
        public decimal TotalPaid { get; set; }
        public decimal BalanceDue { get; set; }
        public string Remarks { get; set; }
        public List<RequestServiceLineItem> Services { get; set; }
        public List<RequestAssignmentLineItem> Assignments { get; set; }
        public List<RequestStatusHistoryLineItem> StatusHistories { get; set; }
        public List<RequestWorkHistoryLineItem> ServiceHistories { get; set; }
        public List<RequestPartUsedLineItem> PartsUsed { get; set; }
        public List<RequestPaymentLineItem> Payments { get; set; }
    }

    public class RequestServiceLineItem { public int RepairRequestServiceId { get; set; } public int ServiceTypeId { get; set; } public string ServiceName { get; set; } public decimal ServiceFee { get; set; } }
    public class RequestAssignmentLineItem { public int TechnicianAssignmentId { get; set; } public int TechnicianId { get; set; } public string TechnicianName { get; set; } public DateTime AssignedDate { get; set; } public string Remarks { get; set; } }
    public class RequestStatusHistoryLineItem { public int RepairStatusHistoryId { get; set; } public string StatusName { get; set; } public string ChangedByUserName { get; set; } public DateTime ChangedAt { get; set; } public string Remarks { get; set; } }
    public class RequestWorkHistoryLineItem { public int ServiceHistoryId { get; set; } public int TechnicianId { get; set; } public string TechnicianName { get; set; } public string Description { get; set; } public DateTime ServiceDate { get; set; } public decimal ServiceCost { get; set; } public string Remarks { get; set; } }
    public class RequestPartUsedLineItem { public int InventoryTransactionId { get; set; } public int InventoryItemId { get; set; } public string ItemName { get; set; } public string TransactionType { get; set; } public int Quantity { get; set; } public decimal UnitPrice { get; set; } public decimal LineTotal { get; set; } public DateTime TransactionDate { get; set; } public string PerformedBy { get; set; } public string Remarks { get; set; } }
    public class RequestPaymentLineItem { public int PaymentId { get; set; } public decimal Amount { get; set; } public string PaymentMethod { get; set; } public string PaymentStatus { get; set; } public DateTime? PaymentDate { get; set; } public string ReferenceNumber { get; set; } }


    public static class InternalGridHelper
    {
        public static DataGridView CreateGrid() { return new DataGridView { ReadOnly = true, AllowUserToAddRows = false, RowHeadersVisible = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, BackgroundColor = Color.White, BorderStyle = BorderStyle.None }; }
    }

}
