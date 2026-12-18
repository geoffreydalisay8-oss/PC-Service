using System;
using System.Collections.Generic;

namespace PCServicesSystem
{
    public enum UserRole
    {
        SuperAdmin,
        Admin,
        Manager,
        Technician,
        Staff
    }

    public enum ApplicationFeature
    {
        AdminAccounts,
        Subscriptions,
        TermsAndConditions,
        Dashboard,
        Branches,
        ServiceTypes,
        ServiceHistory,
        Assignments,
        SalesReport,
        GenerateReports,
        CustomerLoyalty,
        ManagerAccounts,
        StaffTechnicianAccounts,
        Inventory,
        Inquiries,
        Payments,
        FeedbackComplaints,
        ServiceRequests
    }

    public enum CustomerConcernPermission
    {
        View,
        Submit,
        Manage
    }

    public enum CustomerDataPermission
    {
        View,
        Update,
        Delete
    }

    public static class RoleBasedAccess
    {
        private static readonly Dictionary<UserRole, HashSet<ApplicationFeature>> Permissions
            = new Dictionary<UserRole, HashSet<ApplicationFeature>>
            {
                [UserRole.SuperAdmin] = new HashSet<ApplicationFeature>
                {
                    ApplicationFeature.AdminAccounts,
                    ApplicationFeature.Subscriptions,
                    ApplicationFeature.TermsAndConditions
                },
                [UserRole.Manager] = new HashSet<ApplicationFeature>
                {
                    ApplicationFeature.Dashboard,
                    ApplicationFeature.ServiceTypes,
                    ApplicationFeature.ServiceHistory,
                    ApplicationFeature.SalesReport,
                    ApplicationFeature.GenerateReports,
                    ApplicationFeature.CustomerLoyalty,
                    ApplicationFeature.StaffTechnicianAccounts,
                    ApplicationFeature.Inventory
                },
                [UserRole.Admin] = new HashSet<ApplicationFeature>
                {
                    ApplicationFeature.Branches,
                    ApplicationFeature.ServiceHistory,
                    ApplicationFeature.SalesReport,
                    ApplicationFeature.GenerateReports,
                    ApplicationFeature.ManagerAccounts
                },
                [UserRole.Technician] = new HashSet<ApplicationFeature>
                {
                    ApplicationFeature.Dashboard,
                    ApplicationFeature.ServiceHistory,
                    ApplicationFeature.Assignments
                },
                [UserRole.Staff] = new HashSet<ApplicationFeature>
                {
                    ApplicationFeature.Inquiries,
                    ApplicationFeature.Payments,
                    ApplicationFeature.FeedbackComplaints,
                    ApplicationFeature.ServiceRequests
                }
            };

        private static readonly Dictionary<UserRole, HashSet<CustomerConcernPermission>> ConcernPermissions
            = new Dictionary<UserRole, HashSet<CustomerConcernPermission>>
            {
                [UserRole.SuperAdmin] = new HashSet<CustomerConcernPermission>(),
                [UserRole.Admin] = new HashSet<CustomerConcernPermission>(),
                [UserRole.Manager] = new HashSet<CustomerConcernPermission>(),
                [UserRole.Staff] = new HashSet<CustomerConcernPermission>
                {
                    CustomerConcernPermission.View,
                    CustomerConcernPermission.Submit,
                    CustomerConcernPermission.Manage
                },
                [UserRole.Technician] = new HashSet<CustomerConcernPermission>()
            };

        private static readonly Dictionary<UserRole, HashSet<CustomerDataPermission>> CustomerPermissions
            = new Dictionary<UserRole, HashSet<CustomerDataPermission>>
            {
                [UserRole.SuperAdmin] = new HashSet<CustomerDataPermission>(),
                [UserRole.Admin] = new HashSet<CustomerDataPermission>(),
                [UserRole.Manager] = new HashSet<CustomerDataPermission>(),
                [UserRole.Staff] = new HashSet<CustomerDataPermission>(),
                [UserRole.Technician] = new HashSet<CustomerDataPermission>()
            };

        public static bool HasAccess(UserRole role, ApplicationFeature feature)
        {
            HashSet<ApplicationFeature> features;
            return Permissions.TryGetValue(role, out features) && features.Contains(feature);
        }

        public static bool HasCustomerPermission(UserRole role, CustomerDataPermission permission)
        {
            HashSet<CustomerDataPermission> permissions;
            return CustomerPermissions.TryGetValue(role, out permissions) && permissions.Contains(permission);
        }

        public static bool HasConcernPermission(
            UserRole role,
            CustomerConcernPermission permission)
        {
            HashSet<CustomerConcernPermission> permissions;
            return ConcernPermissions.TryGetValue(role, out permissions) &&
                permissions.Contains(permission);
        }

        public static string GetRoleDisplayName(UserRole role)
        {
            switch (role)
            {
                case UserRole.SuperAdmin:
                    return "SUPER ADMIN";
                case UserRole.Admin:
                    return "ADMIN";
                case UserRole.Manager:
                    return "MANAGER";
                case UserRole.Technician:
                    return "TECHNICIAN";
                case UserRole.Staff:
                    return "STAFF";
                default:
                    return role.ToString().ToUpperInvariant();
            }
        }
    }

    public static class CurrentSession
    {
        public static UserRole Role { get; set; } = UserRole.Staff;
        public static string Username { get; set; } = string.Empty;
        public static int UserId { get; set; }
        public static string PlanName { get; set; } = string.Empty;
        public static string PlanTier { get; set; } = "Enterprise";

        public static bool AllowBI => string.Equals(PlanTier, "Pro", StringComparison.OrdinalIgnoreCase)
            || string.Equals(PlanTier, "Enterprise", StringComparison.OrdinalIgnoreCase)
            || string.Equals(PlanTier, "Master", StringComparison.OrdinalIgnoreCase);

        public static bool AllowActions => string.Equals(PlanTier, "Pro", StringComparison.OrdinalIgnoreCase)
            || string.Equals(PlanTier, "Enterprise", StringComparison.OrdinalIgnoreCase)
            || string.Equals(PlanTier, "Master", StringComparison.OrdinalIgnoreCase);

        public static bool AllowBranching => string.Equals(PlanTier, "Enterprise", StringComparison.OrdinalIgnoreCase)
            || string.Equals(PlanTier, "Master", StringComparison.OrdinalIgnoreCase);

        public static void SignOut()
        {
            Role = UserRole.Staff;
            Username = string.Empty;
            UserId = 0;
            PlanName = string.Empty;
            PlanTier = "Enterprise";
            ApiClient.AccessToken = string.Empty;
        }

    }
}