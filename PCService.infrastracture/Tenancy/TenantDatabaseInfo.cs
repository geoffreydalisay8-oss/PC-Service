
namespace PCService.infrastracture.Tenancy
{
    public class TenantDatabaseInfo
    {
        public int CompanyId { get; set; }

        public string ServerName { get; set; } = string.Empty;

        public string DatabaseName { get; set; } = string.Empty;

        public string CredentialKey { get; set; } = string.Empty;
    }
}
