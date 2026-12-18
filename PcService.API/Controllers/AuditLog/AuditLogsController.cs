using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PCService.infrastracture.data;

namespace PCService.API.Controllers
{
    [ApiController]
    public class AuditLogsController : ControllerBase
    {
        private readonly MasterCrmDbContext _context;

        public AuditLogsController(MasterCrmDbContext context)
        {
            _context = context;
        }

        // GET: api/audit-logs  (and api/companies/audit-logs)
        [HttpGet("api/audit-logs")]
        [HttpGet("api/companies/audit-logs")]
        public async Task<IActionResult> GetAllAuditLogs()
        {
            var logs = await ReadAuditLogsAsync(
                @"SELECT TOP 500 a.AuditLogId, a.CompanyId,
                         COALESCE(c.CompanyName, 'Company #' + CAST(a.CompanyId AS NVARCHAR(20))) AS CompanyName,
                         a.Action, a.Details, a.PerformedBy, a.CreatedAt
                  FROM TenantAuditLogs a
                  LEFT JOIN Companies c ON c.CompanyId = a.CompanyId
                  ORDER BY a.CreatedAt DESC, a.AuditLogId DESC",
                null);
            return Ok(logs);
        }

        // GET: api/audit-logs/{id}  (and api/companies/{id}/audit-logs)
        [HttpGet("api/audit-logs/{id:int}")]
        [HttpGet("api/companies/{id:int}/audit-logs")]
        public async Task<IActionResult> GetAuditLogs(int id)
        {
            var logs = await ReadAuditLogsAsync(
                @"SELECT a.AuditLogId, a.CompanyId,
                         COALESCE(c.CompanyName, 'Company #' + CAST(a.CompanyId AS NVARCHAR(20))) AS CompanyName,
                         a.Action, a.Details, a.PerformedBy, a.CreatedAt
                  FROM TenantAuditLogs a
                  LEFT JOIN Companies c ON c.CompanyId = a.CompanyId
                  WHERE a.CompanyId = @cid
                  ORDER BY a.CreatedAt DESC, a.AuditLogId DESC",
                id);
            return Ok(logs);
        }

        private async Task<List<TenantAuditLogDto>> ReadAuditLogsAsync(string sql, int? companyId)
        {
            var logs = new List<TenantAuditLogDto>();
            var conn = _context.Database.GetDbConnection();
            bool shouldClose = conn.State != System.Data.ConnectionState.Open;
            if (shouldClose) await conn.OpenAsync();
            try
            {
                await using var cmd = conn.CreateCommand();
                cmd.CommandText = sql;
                if (companyId.HasValue)
                {
                    var p = cmd.CreateParameter();
                    p.ParameterName = "@cid";
                    p.Value = companyId.Value;
                    cmd.Parameters.Add(p);
                }

                await using var reader = await cmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    logs.Add(new TenantAuditLogDto
                    {
                        AuditLogId = reader.GetInt32(0),
                        CompanyId = reader.GetInt32(1),
                        CompanyName = reader.IsDBNull(2) ? "" : reader.GetString(2),
                        Action = reader.GetString(3),
                        Details = reader.GetString(4),
                        PerformedBy = reader.GetString(5),
                        CreatedAt = reader.GetDateTime(6)
                    });
                }
            }
            finally
            {
                if (shouldClose) await conn.CloseAsync();
            }
            return logs;
        }
    }

    public sealed class TenantAuditLogDto
    {
        public int AuditLogId { get; set; }
        public int CompanyId { get; set; }
        public string CompanyName { get; set; } = string.Empty;
        public string Action { get; set; } = string.Empty;
        public string Details { get; set; } = string.Empty;
        public string PerformedBy { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
    }
}
