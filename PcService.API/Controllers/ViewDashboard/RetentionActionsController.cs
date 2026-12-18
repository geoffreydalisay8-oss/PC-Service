using System.Data.Common;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PCService.API.Services;
using PCService.infrastracture.data;
using PCService.infrastracture.Tenancy;

namespace PCService.API.Controllers
{
    [ApiController]
    [Route("api/companies/{companyId:int}/retention-actions")]
    public class RetentionActionsController : ControllerBase
    {
        private readonly ITenantDbContextFactory _factory;

        public RetentionActionsController(ITenantDbContextFactory factory)
        {
            _factory = factory;
        }

        [HttpGet]
        public async Task<IActionResult> GetAll(
            int companyId,
            [FromQuery] string? kpiKey = null,
            [FromQuery] string? status = null,
            [FromQuery] int? branchId = null)
        {
            await using var db = await _factory.CreateAsync(companyId);
            var effectiveBranchId = await BranchAccessHelper.ResolveEffectiveBranchIdAsync(User, db, branchId);

            var conn = db.Database.GetDbConnection();
            if (conn.State != System.Data.ConnectionState.Open) await conn.OpenAsync();
            await EnsureTableAsync(conn);

            await using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
SELECT RetentionActionId, KpiKey, KpiTitle, ChartName, MetricValue, TargetMetric, ReportingPeriod,
       BranchId, BranchName, Reason, ActionPlan, Status, OutcomeNotes,
       CreatedByUserId, CreatedByName, CreatedAtUtc, UpdatedAtUtc,
       COALESCE(NULLIF(RetentionTitle, ''), KpiTitle + ' Action') AS RetentionTitle
FROM dbo.RetentionActions
WHERE (@kpi IS NULL OR KpiKey = @kpi)
  AND (@status IS NULL OR Status = @status)
  AND (@bid IS NULL OR BranchId = @bid)
ORDER BY
  CASE WHEN Status IN ('Pending', 'Open', 'In Progress', 'Monitoring') THEN 0 ELSE 1 END,
  UpdatedAtUtc DESC, RetentionActionId DESC;";

            AddParam(cmd, "@kpi", string.IsNullOrWhiteSpace(kpiKey) ? DBNull.Value : kpiKey.Trim());
            AddParam(cmd, "@status", string.IsNullOrWhiteSpace(status) ? DBNull.Value : status.Trim());
            AddParam(cmd, "@bid", effectiveBranchId.HasValue && effectiveBranchId.Value > 0 ? effectiveBranchId.Value : DBNull.Value);

            var list = new List<RetentionActionDto>();
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
            {
                list.Add(new RetentionActionDto
                {
                    RetentionActionId = r.GetInt32(0),
                    KpiKey = r.GetString(1),
                    KpiTitle = r.GetString(2),
                    ChartName = r.IsDBNull(3) ? "" : r.GetString(3),
                    MetricValue = r.GetString(4),
                    TargetMetric = r.IsDBNull(5) ? "" : r.GetString(5),
                    ReportingPeriod = r.GetString(6),
                    BranchId = r.IsDBNull(7) ? null : r.GetInt32(7),
                    BranchName = r.IsDBNull(8) ? "All branches" : r.GetString(8),
                    Reason = r.GetString(9),
                    ActionPlan = r.GetString(10),
                    Status = r.GetString(11),
                    OutcomeNotes = r.IsDBNull(12) ? "" : r.GetString(12),
                    CreatedByUserId = r.IsDBNull(13) ? null : r.GetInt32(13),
                    CreatedByName = r.GetString(14),
                    CreatedAtUtc = r.GetDateTime(15),
                    UpdatedAtUtc = r.GetDateTime(16),
                    RetentionTitle = r.IsDBNull(17) ? "" : r.GetString(17)
                });
            }
            return Ok(list);
        }

        [HttpPost]
        public async Task<IActionResult> Create(int companyId, [FromBody] SaveRetentionActionRequest request)
        {
            if (request == null || string.IsNullOrWhiteSpace(request.KpiKey) || string.IsNullOrWhiteSpace(request.KpiTitle))
                return BadRequest("KPI key and title are required.");
            if (string.IsNullOrWhiteSpace(request.Reason))
                return BadRequest("A reason based on the KPI result is required.");
            if (string.IsNullOrWhiteSpace(request.ActionPlan))
                return BadRequest("An action plan is required.");

            await using var db = await _factory.CreateAsync(companyId);
            var effectiveBranchId = await BranchAccessHelper.ResolveEffectiveBranchIdAsync(User, db, request.BranchId);
            string branchName = "All branches";
            if (effectiveBranchId.HasValue && effectiveBranchId.Value > 0)
            {
                branchName = await db.Branches.AsNoTracking()
                    .Where(b => b.BranchId == effectiveBranchId.Value)
                    .Select(b => b.BranchName)
                    .FirstOrDefaultAsync() ?? ("Branch #" + effectiveBranchId.Value);
            }
            else if (!string.IsNullOrWhiteSpace(request.BranchName))
            {
                branchName = request.BranchName.Trim();
            }

            int? userId = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var uid) ? uid : null;
            string actorName = User?.Identity?.Name ?? "Manager";
            if (userId.HasValue)
            {
                var fullName = await db.Users.AsNoTracking()
                    .Where(u => u.UserId == userId.Value)
                    .Select(u => u.FullName)
                    .FirstOrDefaultAsync();
                if (!string.IsNullOrWhiteSpace(fullName)) actorName = fullName;
            }

            var conn = db.Database.GetDbConnection();
            if (conn.State != System.Data.ConnectionState.Open) await conn.OpenAsync();
            await EnsureTableAsync(conn);

            await using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
INSERT INTO dbo.RetentionActions
    (RetentionTitle, KpiKey, KpiTitle, ChartName, MetricValue, TargetMetric, ReportingPeriod, BranchId, BranchName,
     Reason, ActionPlan, Status, OutcomeNotes, CreatedByUserId, CreatedByName, CreatedAtUtc, UpdatedAtUtc)
OUTPUT INSERTED.RetentionActionId
VALUES
    (@rtitle, @kpi, @title, @chart, @metric, @target, @period, @bid, @bname,
     @reason, @plan, @status, @outcome, @uid, @uname, SYSUTCDATETIME(), SYSUTCDATETIME());";

            string retentionTitle = string.IsNullOrWhiteSpace(request.RetentionTitle)
                ? (request.KpiTitle.Trim() + " Retention Action")
                : request.RetentionTitle.Trim();
            AddParam(cmd, "@rtitle", retentionTitle);
            AddParam(cmd, "@kpi", request.KpiKey.Trim());
            AddParam(cmd, "@title", request.KpiTitle.Trim());
            AddParam(cmd, "@chart", string.IsNullOrWhiteSpace(request.ChartName) ? DBNull.Value : request.ChartName.Trim());
            AddParam(cmd, "@metric", string.IsNullOrWhiteSpace(request.MetricValue) ? "—" : request.MetricValue.Trim());
            AddParam(cmd, "@target", string.IsNullOrWhiteSpace(request.TargetMetric) ? DBNull.Value : request.TargetMetric.Trim());
            AddParam(cmd, "@period", string.IsNullOrWhiteSpace(request.ReportingPeriod) ? DateTime.Today.ToString("MMM dd, yyyy") : request.ReportingPeriod.Trim());
            AddParam(cmd, "@bid", effectiveBranchId.HasValue && effectiveBranchId.Value > 0 ? effectiveBranchId.Value : DBNull.Value);
            AddParam(cmd, "@bname", branchName);
            AddParam(cmd, "@reason", request.Reason.Trim());
            AddParam(cmd, "@plan", request.ActionPlan.Trim());
            AddParam(cmd, "@status", NormalizeStatus(request.Status));
            AddParam(cmd, "@outcome", string.IsNullOrWhiteSpace(request.OutcomeNotes) ? DBNull.Value : request.OutcomeNotes.Trim());
            AddParam(cmd, "@uid", (object?)userId ?? DBNull.Value);
            AddParam(cmd, "@uname", actorName);

            int newId = Convert.ToInt32(await cmd.ExecuteScalarAsync());
            return Ok(new { RetentionActionId = newId });
        }

        [HttpPut("{id:int}")]
        public async Task<IActionResult> Update(int companyId, int id, [FromBody] UpdateRetentionActionRequest request)
        {
            if (request == null) return BadRequest("Update payload is required.");

            await using var db = await _factory.CreateAsync(companyId);
            var conn = db.Database.GetDbConnection();
            if (conn.State != System.Data.ConnectionState.Open) await conn.OpenAsync();
            await EnsureTableAsync(conn);

            await using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
UPDATE dbo.RetentionActions
SET RetentionTitle = COALESCE(NULLIF(@rtitle, ''), RetentionTitle),
    Reason = COALESCE(NULLIF(@reason, ''), Reason),
    ActionPlan = COALESCE(NULLIF(@plan, ''), ActionPlan),
    TargetMetric = COALESCE(NULLIF(@target, ''), TargetMetric),
    Status = @status,
    OutcomeNotes = @outcome,
    UpdatedAtUtc = SYSUTCDATETIME()
WHERE RetentionActionId = @id;";

            AddParam(cmd, "@id", id);
            AddParam(cmd, "@rtitle", (request.RetentionTitle ?? "").Trim());
            AddParam(cmd, "@reason", (request.Reason ?? "").Trim());
            AddParam(cmd, "@plan", (request.ActionPlan ?? "").Trim());
            AddParam(cmd, "@target", (request.TargetMetric ?? "").Trim());
            AddParam(cmd, "@status", NormalizeStatus(request.Status));
            AddParam(cmd, "@outcome", string.IsNullOrWhiteSpace(request.OutcomeNotes) ? DBNull.Value : request.OutcomeNotes.Trim());

            int rows = await cmd.ExecuteNonQueryAsync();
            if (rows == 0) return NotFound("Retention action not found.");
            return NoContent();
        }

        [HttpDelete("{id:int}")]
        public async Task<IActionResult> Delete(int companyId, int id)
        {
            await using var db = await _factory.CreateAsync(companyId);
            var conn = db.Database.GetDbConnection();
            if (conn.State != System.Data.ConnectionState.Open) await conn.OpenAsync();
            await EnsureTableAsync(conn);

            await using var cmd = conn.CreateCommand();
            cmd.CommandText = "DELETE FROM dbo.RetentionActions WHERE RetentionActionId = @id;";
            AddParam(cmd, "@id", id);
            int rows = await cmd.ExecuteNonQueryAsync();
            if (rows == 0) return NotFound("Retention action not found.");
            return NoContent();
        }

        private static string NormalizeStatus(string? status)
        {
            var s = (status ?? "Pending").Trim();
            return s switch
            {
                "In Progress" => "In Progress",
                "Completed" => "Completed",
                "Monitoring" => "In Progress",
                _ => "Pending"
            };
        }

        private static async Task EnsureTableAsync(DbConnection conn)
        {
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
IF OBJECT_ID('dbo.RetentionActions', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.RetentionActions (
        RetentionActionId INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        RetentionTitle NVARCHAR(160) NOT NULL DEFAULT(''),
        KpiKey NVARCHAR(60) NOT NULL,
        KpiTitle NVARCHAR(120) NOT NULL,
        ChartName NVARCHAR(120) NULL,
        MetricValue NVARCHAR(80) NOT NULL,
        TargetMetric NVARCHAR(80) NULL,
        ReportingPeriod NVARCHAR(80) NOT NULL,
        BranchId INT NULL,
        BranchName NVARCHAR(120) NULL,
        Reason NVARCHAR(600) NOT NULL,
        ActionPlan NVARCHAR(600) NOT NULL,
        Status NVARCHAR(30) NOT NULL DEFAULT('Pending'),
        OutcomeNotes NVARCHAR(500) NULL,
        CreatedByUserId INT NULL,
        CreatedByName NVARCHAR(120) NOT NULL,
        CreatedAtUtc DATETIME2 NOT NULL DEFAULT(SYSUTCDATETIME()),
        UpdatedAtUtc DATETIME2 NOT NULL DEFAULT(SYSUTCDATETIME())
    );
END;
IF COL_LENGTH('dbo.RetentionActions', 'RetentionTitle') IS NULL
    ALTER TABLE dbo.RetentionActions ADD RetentionTitle NVARCHAR(160) NOT NULL DEFAULT('');";
            await cmd.ExecuteNonQueryAsync();
        }

        private static void AddParam(DbCommand cmd, string name, object value)
        {
            var p = cmd.CreateParameter();
            p.ParameterName = name;
            p.Value = value;
            cmd.Parameters.Add(p);
        }
    }

    public sealed class RetentionActionDto
    {
        public int RetentionActionId { get; set; }
        public string RetentionTitle { get; set; } = string.Empty;
        public string KpiKey { get; set; } = string.Empty;
        public string KpiTitle { get; set; } = string.Empty;
        public string ChartName { get; set; } = string.Empty;
        public string MetricValue { get; set; } = string.Empty;
        public string TargetMetric { get; set; } = string.Empty;
        public string ReportingPeriod { get; set; } = string.Empty;
        public int? BranchId { get; set; }
        public string BranchName { get; set; } = string.Empty;
        public string Reason { get; set; } = string.Empty;
        public string ActionPlan { get; set; } = string.Empty;
        public string Status { get; set; } = "Open";
        public string OutcomeNotes { get; set; } = string.Empty;
        public int? CreatedByUserId { get; set; }
        public string CreatedByName { get; set; } = string.Empty;
        public DateTime CreatedAtUtc { get; set; }
        public DateTime UpdatedAtUtc { get; set; }
    }

    public sealed class SaveRetentionActionRequest
    {
        public string? RetentionTitle { get; set; }
        public string KpiKey { get; set; } = string.Empty;
        public string KpiTitle { get; set; } = string.Empty;
        public string? ChartName { get; set; }
        public string? MetricValue { get; set; }
        public string? TargetMetric { get; set; }
        public string? ReportingPeriod { get; set; }
        public int? BranchId { get; set; }
        public string? BranchName { get; set; }
        public string Reason { get; set; } = string.Empty;
        public string ActionPlan { get; set; } = string.Empty;
        public string? Status { get; set; }
        public string? OutcomeNotes { get; set; }
    }

    public sealed class UpdateRetentionActionRequest
    {
        public string? RetentionTitle { get; set; }
        public string? Reason { get; set; }
        public string? ActionPlan { get; set; }
        public string? TargetMetric { get; set; }
        public string? Status { get; set; }
        public string? OutcomeNotes { get; set; }
    }
}
