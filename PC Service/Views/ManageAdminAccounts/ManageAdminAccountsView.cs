namespace PCServicesSystem.Views.Screens
{
    /// <summary>Super Admin screen for managing business Admin accounts, plans, and renewals.</summary>
    public sealed class ManageAdminAccountsView : UsersView
    {
        public ManageAdminAccountsView() : base(UserRole.SuperAdmin) { }
    }
}
