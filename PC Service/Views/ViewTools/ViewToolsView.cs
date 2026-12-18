namespace PCServicesSystem.Views.Screens
{
    /// <summary>Technician screen for viewing available workshop tools, parts, and equipment loans.</summary>
    public sealed class ViewToolsView : InventoryView
    {
        public ViewToolsView() : base(UserRole.Technician) { }
    }
}
