using System;
using PCServicesSystem.Models;
using PCServicesSystem.Views.Components;
using PCServicesSystem.Views.Screens;

namespace PCServicesSystem.Controllers
{
    /// <summary>Maps each active ScreenKey to its MVC UserControl screen.</summary>
    public static class ScreenFactoryRegistry
    {
        public static ScreenBase Create(ScreenKey key, UserRole role)
        {
            switch (key)
            {
                case ScreenKey.ServiceRequests: return new ServiceRequestsView(role);
                case ScreenKey.Payments: return new PaymentsView(role);
                case ScreenKey.Inquiries: return new InquiriesView();
                case ScreenKey.FeedbackComplaints: return new FeedbackComplaintsView();
                case ScreenKey.Dashboard: return new DashboardView(role);
                case ScreenKey.RetentionManagement: return new RetentionManagementView();
                case ScreenKey.ServiceTypes: return new ServiceTypesView();
                case ScreenKey.ServiceHistory: return new ServiceHistoryView(role);
                case ScreenKey.Inventory: return new InventoryView(role);
                case ScreenKey.ViewTools: return new ViewToolsView();
                case ScreenKey.CustomerLoyalty: return new CustomerLoyaltyView(role);
                case ScreenKey.SalesReport: return new SalesReportView(role);
                case ScreenKey.GenerateReport: return new GenerateReportView(role);
                case ScreenKey.MyAssignments: return new MyAssignmentsView();
                case ScreenKey.Branches: return new BranchesView();
                case ScreenKey.StaffTechnicians: return new ManageStaffTechnicianAccountsView();
                case ScreenKey.ManagerAccounts: return new ManageManagerAccountsView();
                case ScreenKey.AdminAccounts: return new ManageAdminAccountsView();
                case ScreenKey.Subscription: return new SubscriptionsView();
                case ScreenKey.MySubscription: return new MySubscriptionView();
                case ScreenKey.AuditLog: return new AuditLogView();
                case ScreenKey.TermsAndConditions: return new TermsView();
                default: throw new InvalidOperationException("Unsupported screen: " + key);
            }
        }
    }
}
