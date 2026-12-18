using System;
using System.Collections.Generic;
using System.Linq;

namespace PCServicesSystem.Models
{
    public enum ScreenKey
    {
        Dashboard,
        ServiceRequests,
        Payments,
        Inquiries,
        FeedbackComplaints,
        ServiceTypes,
        ServiceHistory,
        SalesReport,
        GenerateReport,
        CustomerLoyalty,
        StaffTechnicians,
        Inventory,
        MyAssignments,
        Branches,
        ManagerAccounts,
        AdminAccounts,
        Subscription,
        TermsAndConditions,
        AuditLog,
        MySubscription,
        ViewTools,
        RetentionManagement
    }

    public sealed class RoleMenuItem
    {
        public string Icon { get; private set; }
        public string Label { get; private set; }
        public ScreenKey Screen { get; private set; }

        public RoleMenuItem(string icon, string label, ScreenKey screen)
        {
            Icon = icon;
            Label = label;
            Screen = screen;
        }
    }

    /// <summary>
    /// Declarative role-to-menu matrix used both to render the sidebar and to guard screen loading.
    /// </summary>
    public static class RoleMenuConfig
    {
        private static readonly Dictionary<UserRole, IReadOnlyList<RoleMenuItem>> Matrix =
            new Dictionary<UserRole, IReadOnlyList<RoleMenuItem>>
            {
                [UserRole.SuperAdmin] = new[]
                {
                    new RoleMenuItem("\u263A", "Manage Admin accounts", ScreenKey.AdminAccounts),
                    new RoleMenuItem("\u2605", "Manage Subscription", ScreenKey.Subscription),
                    new RoleMenuItem("\u23F1", "Audit Log", ScreenKey.AuditLog),
                    new RoleMenuItem("\u2630", "Terms and Conditions", ScreenKey.TermsAndConditions)
                },
                [UserRole.Admin] = new[]
                {
                    new RoleMenuItem("\u25A3", "View Dashboard", ScreenKey.Dashboard),
                    new RoleMenuItem("\u2302", "Manage Branches", ScreenKey.Branches),
                    new RoleMenuItem("\u263A", "Manage Manager accounts", ScreenKey.ManagerAccounts),
                    new RoleMenuItem("\u2605", "Customer Loyalty", ScreenKey.CustomerLoyalty),
                    new RoleMenuItem("\u25A4", "Generate Report", ScreenKey.SalesReport),
                    new RoleMenuItem("\u2605", "Retention Management", ScreenKey.RetentionManagement),
                    new RoleMenuItem("\u2605", "My Subscription", ScreenKey.MySubscription)
                },
                [UserRole.Manager] = new[]
                {
                    new RoleMenuItem("\u25A3", "View Dashboard", ScreenKey.Dashboard),
                    new RoleMenuItem("\u2699", "Manage Service Types", ScreenKey.ServiceTypes),
                    new RoleMenuItem("\u23F1", "View Service History", ScreenKey.ServiceHistory),
                    new RoleMenuItem("\u25A4", "Generate Report", ScreenKey.SalesReport),
                    new RoleMenuItem("\u2605", "Retention Management", ScreenKey.RetentionManagement),
                    new RoleMenuItem("\u2605", "Customer Loyalty", ScreenKey.CustomerLoyalty),
                    new RoleMenuItem("\u263A", "Manage Staff / Technician", ScreenKey.StaffTechnicians),
                    new RoleMenuItem("\u25A6", "Inventory & Tools", ScreenKey.Inventory)
                },
                [UserRole.Technician] = new[]
                {
                    new RoleMenuItem("\u25A3", "View Dashboard", ScreenKey.Dashboard),
                    new RoleMenuItem("\u2611", "My Assignment", ScreenKey.MyAssignments),
                    new RoleMenuItem("\u23F1", "View Service History", ScreenKey.ServiceHistory),
                    new RoleMenuItem("\u25A6", "View Tools", ScreenKey.ViewTools)
                },
                [UserRole.Staff] = new[]
                {
                    new RoleMenuItem("\u2692", "Manage Service Request", ScreenKey.ServiceRequests),
                    new RoleMenuItem("\u2696", "Manage Payment", ScreenKey.Payments),
                    new RoleMenuItem("\u2709", "Inquiries", ScreenKey.Inquiries),
                    new RoleMenuItem("\u2691", "Feedback and Complaints", ScreenKey.FeedbackComplaints)
                }
            };

        public static IReadOnlyList<RoleMenuItem> GetMenuForRole(UserRole role)
        {
            IReadOnlyList<RoleMenuItem> items;
            if (!Matrix.TryGetValue(role, out items))
                return Array.Empty<RoleMenuItem>();

            if (role == UserRole.SuperAdmin)
                return items;

            return items
                .Where(x =>
                    ((x.Screen != ScreenKey.Dashboard && x.Screen != ScreenKey.RetentionManagement) || CurrentSession.AllowBI) &&
                    (x.Screen != ScreenKey.Branches || CurrentSession.AllowBranching))
                .Select(x => (x.Screen == ScreenKey.SalesReport && !CurrentSession.AllowBI)
                    ? new RoleMenuItem(x.Icon, "Generate Report", ScreenKey.GenerateReport)
                    : x)
                .ToArray();
        }

        public static bool IsAllowed(UserRole role, ScreenKey screen)
        {
            return GetMenuForRole(role).Any(x => x.Screen == screen);
        }

        public static string GetRoleSubtitle(UserRole role)
        {
            switch (role)
            {
                case UserRole.SuperAdmin: return "Super admin";
                case UserRole.Admin: return "Admin";
                case UserRole.Manager: return "Manager";
                case UserRole.Technician: return "Technician";
                case UserRole.Staff: return "Staff";
                default: return role.ToString();
            }
        }
    }
}
