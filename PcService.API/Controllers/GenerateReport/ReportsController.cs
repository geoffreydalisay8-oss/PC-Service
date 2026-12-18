using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PCService.infrastracture.Tenancy;

namespace PCService.API.Controllers
{
    [ApiController]
    [Route("api/companies/{companyId:int}/reports")]
    public class ReportsController : ControllerBase
    {
        private readonly ITenantDbContextFactory _factory;
        public ReportsController(ITenantDbContextFactory factory) { _factory = factory; }

        [HttpGet("sales")]
        public async Task<IActionResult> GetSales(int companyId, [FromQuery] DateTime? from, [FromQuery] DateTime? to, [FromQuery] int? branchId)
        {
            var start = (from ?? DateTime.UtcNow.AddMonths(-1)).ToUniversalTime();
            var end = (to ?? DateTime.UtcNow).ToUniversalTime();
            await using var db = await _factory.CreateAsync(companyId);
            branchId = await PCService.API.Services.BranchAccessHelper.ResolveEffectiveBranchIdAsync(User, db, branchId);

            var paymentQuery = db.Payments.AsNoTracking()
                .Where(x => x.PaymentStatus == "Paid" && x.PaymentDate >= start && x.PaymentDate <= end);
            if (branchId.HasValue && branchId.Value > 0)
                paymentQuery = paymentQuery.Where(x => x.ServiceRequest.BranchId == branchId.Value);

            var payments = await paymentQuery.ToListAsync();

            var byMethod = payments
                .GroupBy(x => x.PaymentMethod)
                .Select(x => new SalesMethodRow { PaymentMethod = x.Key, Transactions = x.Count(), Amount = x.Sum(p => p.Amount) })
                .OrderByDescending(x => x.Amount)
                .ToList();
            var dailySales = payments
                .Where(x => x.PaymentDate.HasValue)
                .GroupBy(x => x.PaymentDate.GetValueOrDefault().Date)
                .Select(x => new SalesTrendRow { Date = x.Key, Amount = x.Sum(payment => payment.Amount) })
                .OrderBy(x => x.Date)
                .ToList();

            return Ok(new SalesReportResponse
            {
                From = start,
                To = end,
                TransactionCount = payments.Count,
                TotalSales = payments.Sum(x => (decimal?)x.Amount) ?? 0,
                ByPaymentMethod = byMethod,
                DailySales = dailySales
            });
        }

        [HttpGet("service-summary")]
        public async Task<IActionResult> GetServiceSummary(int companyId, [FromQuery] int? technicianId)
        {
            if (User.IsInRole("Technician"))
            {
                if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var currentUserId))
                    return Forbid();
                if (technicianId.HasValue && technicianId.Value != currentUserId)
                    return Forbid();
                technicianId = currentUserId;
            }

            await using var db = await _factory.CreateAsync(companyId);
            var effectiveBranchId = await PCService.API.Services.BranchAccessHelper.ResolveEffectiveBranchIdAsync(User, db, null);
            var requestQuery = db.ServiceRequests.AsNoTracking();
            if (effectiveBranchId.HasValue && effectiveBranchId.Value > 0)
                requestQuery = requestQuery.Where(x => x.BranchId == effectiveBranchId.Value);
            if (technicianId.HasValue)
                requestQuery = requestQuery.Where(request => db.TechnicianAssignments
                    .Any(assignment => assignment.ServiceRequestId == request.ServiceRequestId &&
                        assignment.TechnicianId == technicianId.Value));
            var statusCounts = await requestQuery
                .GroupBy(x => x.RepairStatus.StatusName)
                .Select(x => new StatusCountRow { Status = x.Key, Count = x.Count() })
                .OrderByDescending(x => x.Count)
                .ToListAsync();

            var closedQuery = db.ServiceRequests.AsNoTracking()
                .Include(x => x.RepairStatus)
                .Include(x => x.Customer)
                .Include(x => x.Device)
                .Include(x => x.Assignments).ThenInclude(a => a.Technician)
                .Include(x => x.ServiceHistories).ThenInclude(h => h.Technician)
                .Where(x => x.RepairStatus.StatusName == "Completed" || x.RepairStatus.StatusName == "Cancelled");

            if (effectiveBranchId.HasValue && effectiveBranchId.Value > 0)
                closedQuery = closedQuery.Where(x => x.BranchId == effectiveBranchId.Value);

            if (technicianId.HasValue)
            {
                var tid = technicianId.Value;
                closedQuery = closedQuery.Where(x =>
                    x.Assignments.Any(a => a.TechnicianId == tid) ||
                    x.ServiceHistories.Any(h => h.TechnicianId == tid));
            }

            var closedRequests = await closedQuery
                .OrderByDescending(x => x.ActualCompletionDate ?? x.RequestDate)
                .Take(200)
                .ToListAsync();

            var recentHistory = closedRequests.Select(x =>
            {
                var latestWork = x.ServiceHistories
                    .OrderByDescending(h => h.ServiceDate)
                    .FirstOrDefault();
                var techName = latestWork?.Technician?.FullName
                    ?? x.Assignments.OrderByDescending(a => a.AssignedDate).FirstOrDefault()?.Technician?.FullName
                    ?? "Unassigned";
                var workSummary = x.ServiceHistories.Any()
                    ? string.Join(" | ", x.ServiceHistories.OrderBy(h => h.ServiceDate).Select(h => h.Description))
                    : $"[{x.RepairStatus.StatusName}] {x.ProblemDescription}";

                return new
                {
                    ServiceHistoryId = latestWork?.ServiceHistoryId ?? x.ServiceRequestId,
                    x.ServiceRequestId,
                    x.RequestNumber,
                    CustomerName = x.Customer?.FullName ?? string.Empty,
                    Device = ((x.Device?.Brand ?? string.Empty) + " " + (x.Device?.Model ?? string.Empty)).Trim(),
                    SerialNumber = x.Device?.SerialNumber ?? string.Empty,
                    Status = x.RepairStatus?.StatusName ?? "Completed",
                    Description = workSummary,
                    ServiceCost = 0m,
                    Remarks = x.Remarks,
                    PerformedDate = x.ActualCompletionDate ?? latestWork?.ServiceDate ?? x.RequestDate,
                    TechnicianName = techName
                };
            }).ToList();

            return Ok(new { StatusCounts = statusCounts, RecentHistory = recentHistory });
        }

        [HttpGet("kpi-drilldown")]
        public async Task<IActionResult> GetKpiDrilldown(
            int companyId,
            [FromQuery] string kpi,
            [FromQuery] DateTime? from,
            [FromQuery] DateTime? to,
            [FromQuery] int? branchId)
        {
            var start = (from ?? DateTime.Today.AddDays(-30)).ToUniversalTime();
            var end = (to ?? DateTime.Today.AddDays(1).AddTicks(-1)).ToUniversalTime();
            if (start > end) (start, end) = (end, start);

            var span = end - start;
            var prevEnd = start.AddTicks(-1);
            var prevStart = prevEnd - span;
            bool isSingleDay = (end.ToLocalTime().Date - start.ToLocalTime().Date).TotalDays < 1;

            string periodLabel = $"{start.ToLocalTime():MMM dd, yyyy} – {end.ToLocalTime():MMM dd, yyyy}";
            await using var db = await _factory.CreateAsync(companyId);

            string branchLabel = "All branches";
            if (branchId.HasValue && branchId.Value > 0)
            {
                branchLabel = await db.Branches.AsNoTracking()
                    .Where(b => b.BranchId == branchId.Value)
                    .Select(b => b.BranchName)
                    .FirstOrDefaultAsync() ?? $"Branch #{branchId.Value}";
            }

            string key = (kpi ?? "total-revenue").Trim().ToLowerInvariant();
            const string repeatDefinition = "A customer is counted as returning if they have 2 or more repair requests in the selected period.";

            var paidCurrQ = db.Payments.AsNoTracking()
                .Where(p => p.PaymentStatus == "Paid" && p.PaymentDate >= start && p.PaymentDate <= end);
            var paidPrevQ = db.Payments.AsNoTracking()
                .Where(p => p.PaymentStatus == "Paid" && p.PaymentDate >= prevStart && p.PaymentDate <= prevEnd);
            var reqCurrQ = db.ServiceRequests.AsNoTracking()
                .Where(r => r.RequestDate >= start && r.RequestDate <= end);
            var reqPrevQ = db.ServiceRequests.AsNoTracking()
                .Where(r => r.RequestDate >= prevStart && r.RequestDate <= prevEnd);

            if (branchId.HasValue && branchId.Value > 0)
            {
                int bid = branchId.Value;
                paidCurrQ = paidCurrQ.Where(p => p.ServiceRequest.BranchId == bid);
                paidPrevQ = paidPrevQ.Where(p => p.ServiceRequest.BranchId == bid);
                reqCurrQ = reqCurrQ.Where(r => r.BranchId == bid);
                reqPrevQ = reqPrevQ.Where(r => r.BranchId == bid);
            }

            // 1. ADMIN: TOTAL REVENUE
            if (key is "total-revenue" or "total-sales")
            {
                var currAgg = await paidCurrQ
                    .GroupBy(_ => 1)
                    .Select(g => new { Total = g.Sum(x => x.Amount), Count = g.Count() })
                    .FirstOrDefaultAsync();
                decimal total = currAgg?.Total ?? 0m;
                int txCount = currAgg?.Count ?? 0;
                decimal avgTx = txCount > 0 ? total / txCount : 0m;
                decimal prevTotal = await paidPrevQ.SumAsync(x => (decimal?)x.Amount) ?? 0m;
                var (chgText, chgDir, chgPhrase) = FormatChange(total, prevTotal);

                List<KpiChartPoint> trendPoints;
                if (isSingleDay)
                {
                    var byHour = await paidCurrQ
                        .Where(p => p.PaymentDate.HasValue)
                        .GroupBy(p => p.PaymentDate!.Value.Hour)
                        .Select(g => new { Hour = g.Key, Amount = g.Sum(x => x.Amount) })
                        .OrderBy(x => x.Hour)
                        .ToListAsync();
                    trendPoints = byHour.Select(x => new KpiChartPoint
                    {
                        Key = x.Hour.ToString("00"),
                        Label = new DateTime(2000, 1, 1, x.Hour, 0, 0).ToString("h tt"),
                        Value = x.Amount
                    }).ToList();
                }
                else
                {
                    var byDay = await paidCurrQ
                        .Where(p => p.PaymentDate.HasValue)
                        .GroupBy(p => p.PaymentDate!.Value.Date)
                        .Select(g => new { Day = g.Key, Amount = g.Sum(x => x.Amount) })
                        .OrderBy(x => x.Day)
                        .ToListAsync();
                    trendPoints = byDay.Select(x => new KpiChartPoint
                    {
                        Key = x.Day.ToString("yyyy-MM-dd"),
                        Label = x.Day.ToString("MMM dd"),
                        Value = x.Amount
                    }).ToList();
                }

                var byBranch = await paidCurrQ
                    .GroupBy(p => p.ServiceRequest.Branch != null ? p.ServiceRequest.Branch.BranchName : "Main")
                    .Select(g => new KpiChartPoint { Key = g.Key, Label = g.Key, Value = g.Sum(x => x.Amount) })
                    .OrderByDescending(x => x.Value)
                    .ToListAsync();

                var topBranch = byBranch.FirstOrDefault();
                decimal topShare = (topBranch != null && total > 0) ? (topBranch.Value / total) * 100m : 0m;

                var rows = await paidCurrQ
                    .OrderByDescending(p => p.PaymentDate)
                    .Take(200)
                    .Select(p => new KpiTableRow
                    {
                        EntityId = p.ServiceRequestId,
                        Col1 = "PAY-" + p.PaymentId.ToString("D5"),
                        Col2 = p.PaymentDate.HasValue ? p.PaymentDate.Value.ToLocalTime().ToString("MMM dd, yyyy h:mm tt") : "—",
                        Col3 = p.ServiceRequest.Customer.FullName,
                        Col4 = p.ServiceRequest.Branch != null ? p.ServiceRequest.Branch.BranchName : "Main",
                        Col5 = p.RecordedByUser != null ? p.RecordedByUser.FullName : "Staff",
                        Col6 = p.ServiceRequest.Services.Any()
                            ? string.Join(", ", p.ServiceRequest.Services.Select(s => s.ServiceType.ServiceName))
                            : (p.ServiceRequest.Device.Brand + " " + p.ServiceRequest.Device.Model).Trim(),
                        Col7 = (p.Remarks != null && p.Remarks.Contains("Promo:")) ? p.Remarks : "—",
                        Col8 = FormatPeso(p.Amount)
                    }).ToListAsync();

                string desc =
                    $"Total Revenue measures all paid repair payments collected across {branchLabel} from {periodLabel}. " +
                    $"Total paid revenue reached {FormatPeso(total)} across {txCount:N0} payment(s) (average {FormatPeso(avgTx)} per payment), which is {chgPhrase} compared to the previous period." +
                    (topBranch != null && total > 0 ? $" {topBranch.Label} led all branches with {FormatPeso(topBranch.Value)} ({topShare:N1}% of total revenue)." : "");

                return Ok(new KpiDrilldownResponse
                {
                    KpiKey = key,
                    KpiTitle = "Total Revenue",
                    PeriodLabel = periodLabel,
                    BranchLabel = branchLabel,
                    Description = desc,
                    RowActionType = "receipt",
                    SummaryMetrics = new List<KpiMetricItem>
                    {
                        new() { Label = "Total Revenue", Value = FormatPeso(total), ChangeText = chgText, ChangeDirection = chgDir },
                        new() { Label = "vs Previous Period", Value = chgText, ChangeText = FormatPeso(prevTotal) + " prior", ChangeDirection = chgDir },
                        new() { Label = "Paid Payments", Value = txCount.ToString("N0") },
                        new() { Label = "Avg / Payment", Value = FormatPeso(avgTx) }
                    },
                    PrimaryChart = new KpiChartBlock
                    {
                        Title = isSingleDay ? "Sales by Hour" : "Sales by Day",
                        Subtitle = periodLabel,
                        Kind = "LineArea",
                        FormatAsCurrency = true,
                        Points = trendPoints
                    },
                    SecondaryChart = new KpiChartBlock
                    {
                        Title = "By Branch",
                        Subtitle = "Paid repair revenue by branch",
                        Kind = "HorizontalBar",
                        FormatAsCurrency = true,
                        Points = byBranch
                    },
                    Columns = new List<string> { "Receipt", "Date & Time", "Customer", "Branch", "Handled by", "Service / Device", "Promo", "Total" },
                    Rows = rows
                });
            }

            // 2. ADMIN: ACTIVE BRANCHES
            if (key == "active-branches")
            {
                var branchQ = db.Branches.AsNoTracking().Where(b => b.IsActive);
                if (branchId.HasValue && branchId.Value > 0)
                    branchQ = branchQ.Where(b => b.BranchId == branchId.Value);

                var branches = await branchQ.OrderBy(b => b.BranchName).ToListAsync();
                var salesByBranch = await paidCurrQ
                    .Where(p => p.ServiceRequest.BranchId.HasValue)
                    .GroupBy(p => p.ServiceRequest.BranchId!.Value)
                    .Select(g => new { BranchId = g.Key, Sales = g.Sum(x => x.Amount) })
                    .ToDictionaryAsync(x => x.BranchId, x => x.Sales);
                var reqsByBranch = await reqCurrQ
                    .Where(r => r.BranchId.HasValue)
                    .GroupBy(r => r.BranchId!.Value)
                    .Select(g => new { BranchId = g.Key, Count = g.Count() })
                    .ToDictionaryAsync(x => x.BranchId, x => x.Count);

                var chartPts = branches.Select(b => new KpiChartPoint
                {
                    Key = b.BranchName,
                    Label = b.BranchName,
                    Value = salesByBranch.TryGetValue(b.BranchId, out var s) ? s : 0m
                }).OrderByDescending(x => x.Value).ToList();

                decimal totalSales = chartPts.Sum(x => x.Value);
                int totalReqs = reqsByBranch.Values.Sum();
                var topBranch = chartPts.FirstOrDefault();
                decimal topShare = (topBranch != null && totalSales > 0) ? (topBranch.Value / totalSales) * 100m : 0m;

                string desc =
                    $"Active Branches tracks all operating service locations for {branchLabel} from {periodLabel}. " +
                    $"{branches.Count:N0} active branch(es) handled {totalReqs:N0} repair request(s) and generated {FormatPeso(totalSales)} in paid revenue." +
                    (topBranch != null && totalSales > 0 ? $" {topBranch.Label} was the top-performing branch with {FormatPeso(topBranch.Value)} ({topShare:N1}% share)." : "");

                return Ok(new KpiDrilldownResponse
                {
                    KpiKey = key,
                    KpiTitle = "Active Branches",
                    PeriodLabel = periodLabel,
                    BranchLabel = branchLabel,
                    Description = desc,
                    RowActionType = "none",
                    SummaryMetrics = new List<KpiMetricItem>
                    {
                        new() { Label = "Active Branches", Value = branches.Count.ToString("N0") },
                        new() { Label = "Branch Revenue", Value = FormatPeso(totalSales) },
                        new() { Label = "Repair Requests", Value = totalReqs.ToString("N0") },
                        new() { Label = "Top Branch", Value = topBranch != null ? topBranch.Label : "—" }
                    },
                    PrimaryChart = new KpiChartBlock
                    {
                        Title = "Branch Sales Comparison",
                        Subtitle = periodLabel,
                        Kind = "HorizontalBar",
                        FormatAsCurrency = true,
                        Points = chartPts
                    },
                    Columns = new List<string> { "Branch", "Address", "Contact", "Requests", "Paid Sales" },
                    Rows = branches.Select(b => new KpiTableRow
                    {
                        EntityId = b.BranchId,
                        Col1 = b.BranchName,
                        Col2 = b.Address ?? "—",
                        Col3 = b.ContactNumber ?? "—",
                        Col4 = (reqsByBranch.TryGetValue(b.BranchId, out var c) ? c : 0).ToString("N0"),
                        Col5 = FormatPeso(salesByBranch.TryGetValue(b.BranchId, out var s) ? s : 0m)
                    }).ToList()
                });
            }

            // 3. ADMIN: MANAGER & TEAM ACCOUNTS
            if (key == "manager-accounts")
            {
                var userQ = db.Users.AsNoTracking().Include(u => u.Role).Include(u => u.Branch).AsQueryable();
                if (branchId.HasValue && branchId.Value > 0)
                    userQ = userQ.Where(u => u.BranchId == branchId.Value);

                var users = await userQ.OrderBy(u => u.Role.RoleName).ThenBy(u => u.FullName).ToListAsync();
                int activeCount = users.Count(u => u.IsActive);
                int mgrCount = users.Count(u => u.Role != null && u.Role.RoleName == "Manager");
                int techCount = users.Count(u => u.Role != null && u.Role.RoleName == "Technician");

                var byRole = users
                    .GroupBy(u => u.Role != null ? u.Role.RoleName : "User")
                    .Select(g => new KpiChartPoint { Key = g.Key, Label = g.Key, Value = g.Count() })
                    .OrderByDescending(x => x.Value)
                    .ToList();
                var topRole = byRole.FirstOrDefault();

                string desc =
                    $"Manager & Team Accounts lists all registered staff, technicians, managers, and admins for {branchLabel}. " +
                    $"There are {users.Count:N0} total account(s) ({activeCount:N0} active), including {mgrCount:N0} Manager(s) and {techCount:N0} Technician(s)." +
                    (topRole != null ? $" The largest role group is {topRole.Label} with {topRole.Value:N0} account(s)." : "");

                return Ok(new KpiDrilldownResponse
                {
                    KpiKey = key,
                    KpiTitle = "Manager & Team Accounts",
                    PeriodLabel = periodLabel,
                    BranchLabel = branchLabel,
                    Description = desc,
                    RowActionType = "none",
                    SummaryMetrics = new List<KpiMetricItem>
                    {
                        new() { Label = "Total Accounts", Value = users.Count.ToString("N0") },
                        new() { Label = "Active Accounts", Value = activeCount.ToString("N0") },
                        new() { Label = "Managers", Value = mgrCount.ToString("N0") },
                        new() { Label = "Technicians", Value = techCount.ToString("N0") }
                    },
                    PrimaryChart = new KpiChartBlock
                    {
                        Title = "Accounts by Role",
                        Subtitle = "Team distribution by role",
                        Kind = "Donut",
                        FormatAsCurrency = false,
                        Points = byRole
                    },
                    Columns = new List<string> { "Full Name", "Username", "Role", "Branch", "Status" },
                    Rows = users.Select(u => new KpiTableRow
                    {
                        EntityId = u.UserId,
                        Col1 = u.FullName,
                        Col2 = u.Username,
                        Col3 = u.Role != null ? u.Role.RoleName : "—",
                        Col4 = u.Branch != null ? u.Branch.BranchName : "All branches",
                        Col5 = u.IsActive ? "Active" : "Inactive"
                    }).ToList()
                });
            }

            // 4. ADMIN: SERVICE WORK LOGS
            if (key == "service-work-logs")
            {
                var histCurrQ = db.ServiceHistories.AsNoTracking()
                    .Where(h => h.ServiceDate >= start && h.ServiceDate <= end);
                var histPrevQ = db.ServiceHistories.AsNoTracking()
                    .Where(h => h.ServiceDate >= prevStart && h.ServiceDate <= prevEnd);
                if (branchId.HasValue && branchId.Value > 0)
                {
                    int bid = branchId.Value;
                    histCurrQ = histCurrQ.Where(h => h.ServiceRequest.BranchId == bid);
                    histPrevQ = histPrevQ.Where(h => h.ServiceRequest.BranchId == bid);
                }

                int currLogs = await histCurrQ.CountAsync();
                int prevLogs = await histPrevQ.CountAsync();
                var (chgText, chgDir, chgPhrase) = FormatChange(currLogs, prevLogs);

                var byTech = await histCurrQ
                    .GroupBy(h => h.Technician != null ? h.Technician.FullName : "Unassigned")
                    .Select(g => new KpiChartPoint { Key = g.Key, Label = g.Key, Value = g.Count() })
                    .OrderByDescending(x => x.Value)
                    .ToListAsync();
                var topTech = byTech.FirstOrDefault();
                decimal topShare = (topTech != null && currLogs > 0) ? (topTech.Value / currLogs) * 100m : 0m;

                var rows = await histCurrQ
                    .OrderByDescending(h => h.ServiceDate)
                    .Take(200)
                    .Select(h => new KpiTableRow
                    {
                        EntityId = h.ServiceRequestId,
                        Col1 = h.ServiceRequest.RequestNumber,
                        Col2 = h.Technician != null ? h.Technician.FullName : "Unassigned",
                        Col3 = h.ServiceRequest.Customer.FullName,
                        Col4 = (h.ServiceRequest.Device.Brand + " " + h.ServiceRequest.Device.Model).Trim(),
                        Col5 = h.ServiceDate.ToLocalTime().ToString("MMM dd, yyyy"),
                        Col6 = h.Description
                    }).ToListAsync();

                string desc =
                    $"Service Work Logs counts every technician repair entry recorded in {branchLabel} from {periodLabel}. " +
                    $"A total of {currLogs:N0} work log(s) were recorded across {byTech.Count:N0} technician(s), which is {chgPhrase} compared to the previous period." +
                    (topTech != null && currLogs > 0 ? $" {topTech.Label} logged the most entries with {topTech.Value:N0} ({topShare:N1}% share)." : "");

                return Ok(new KpiDrilldownResponse
                {
                    KpiKey = key,
                    KpiTitle = "Service Work Logs",
                    PeriodLabel = periodLabel,
                    BranchLabel = branchLabel,
                    Description = desc,
                    RowActionType = "receipt",
                    SummaryMetrics = new List<KpiMetricItem>
                    {
                        new() { Label = "Work Logs", Value = currLogs.ToString("N0"), ChangeText = chgText, ChangeDirection = chgDir },
                        new() { Label = "vs Previous Period", Value = chgText, ChangeText = prevLogs.ToString("N0") + " prior", ChangeDirection = chgDir },
                        new() { Label = "Active Technicians", Value = byTech.Count.ToString("N0") },
                        new() { Label = "Top Technician", Value = topTech != null ? topTech.Label : "—" }
                    },
                    PrimaryChart = new KpiChartBlock
                    {
                        Title = "Technician Workload",
                        Subtitle = "Work logs recorded per technician",
                        Kind = "HorizontalBar",
                        FormatAsCurrency = false,
                        Points = byTech
                    },
                    Columns = new List<string> { "Request #", "Technician", "Customer", "Device", "Date", "Work Done" },
                    Rows = rows
                });
            }

            // 5. MANAGER: OPEN REQUESTS
            if (key is "open-requests" or "orders")
            {
                var openQ = db.ServiceRequests.AsNoTracking()
                    .Where(r => r.RepairStatus.StatusName != "Completed" && r.RepairStatus.StatusName != "Cancelled");
                if (branchId.HasValue && branchId.Value > 0)
                    openQ = openQ.Where(r => r.BranchId == branchId.Value);

                int openCount = await openQ.CountAsync();
                decimal openValue = await openQ.SumAsync(r => (decimal?)(r.FinalCost ?? r.EstimatedCost)) ?? 0m;

                var byStatus = await openQ
                    .GroupBy(r => r.RepairStatus.StatusName)
                    .Select(g => new KpiChartPoint { Key = g.Key, Label = g.Key, Value = g.Count() })
                    .OrderByDescending(x => x.Value)
                    .ToListAsync();

                var topServices = await db.RepairRequestServices.AsNoTracking()
                    .Where(s => s.ServiceRequest.RepairStatus.StatusName != "Completed" && s.ServiceRequest.RepairStatus.StatusName != "Cancelled")
                    .GroupBy(s => s.ServiceType.ServiceName)
                    .Select(g => new KpiChartPoint { Key = g.Key, Label = g.Key, Value = g.Count() })
                    .OrderByDescending(x => x.Value)
                    .Take(5)
                    .ToListAsync();

                var topStatus = byStatus.FirstOrDefault();
                decimal topShare = (topStatus != null && openCount > 0) ? (topStatus.Value / openCount) * 100m : 0m;

                var rows = await openQ
                    .OrderByDescending(r => r.RequestDate)
                    .Take(200)
                    .Select(r => new KpiTableRow
                    {
                        EntityId = r.ServiceRequestId,
                        Col1 = r.RequestNumber,
                        Col2 = r.Customer.FullName,
                        Col3 = (r.Device.Brand + " " + r.Device.Model).Trim(),
                        Col4 = r.Services.Any() ? string.Join(", ", r.Services.Select(s => s.ServiceType.ServiceName)) : r.ProblemDescription,
                        Col5 = r.RepairStatus.StatusName,
                        Col6 = FormatPeso(r.FinalCost ?? r.EstimatedCost)
                    }).ToListAsync();

                string desc =
                    $"Open Requests tracks all active repair tickets not yet completed or cancelled in {branchLabel}. " +
                    $"There are currently {openCount:N0} open repair request(s) worth {FormatPeso(openValue)} in estimated service value." +
                    (topStatus != null && openCount > 0 ? $" The largest open stage is {topStatus.Label} with {topStatus.Value:N0} ticket(s) ({topShare:N1}% of open queue)." : "");

                return Ok(new KpiDrilldownResponse
                {
                    KpiKey = key,
                    KpiTitle = "Open Requests",
                    PeriodLabel = "Current active queue",
                    BranchLabel = branchLabel,
                    Description = desc,
                    RowActionType = "receipt",
                    SummaryMetrics = new List<KpiMetricItem>
                    {
                        new() { Label = "Open Requests", Value = openCount.ToString("N0") },
                        new() { Label = "Estimated Value", Value = FormatPeso(openValue) },
                        new() { Label = "Top Stage", Value = topStatus != null ? topStatus.Label : "—" },
                        new() { Label = "Ready for Pickup", Value = (byStatus.FirstOrDefault(x => x.Label == "Ready for Pickup")?.Value ?? 0).ToString("N0") }
                    },
                    PrimaryChart = new KpiChartBlock
                    {
                        Title = "Open Requests by Status",
                        Subtitle = "Current active pipeline",
                        Kind = "Bar",
                        FormatAsCurrency = false,
                        Points = byStatus
                    },
                    SecondaryChart = new KpiChartBlock
                    {
                        Title = "Top 5 Services in Queue",
                        Subtitle = "Most common active repair services",
                        Kind = "HorizontalBar",
                        FormatAsCurrency = false,
                        Points = topServices
                    },
                    Columns = new List<string> { "Request #", "Customer", "Device", "Service / Issue", "Status", "Total" },
                    Rows = rows
                });
            }

            // 6. MANAGER: REVENUE TODAY
            if (key == "revenue-today")
            {
                var todayStart = DateTime.Today.ToUniversalTime();
                var todayEnd = DateTime.Today.AddDays(1).AddTicks(-1).ToUniversalTime();
                var yestStart = DateTime.Today.AddDays(-1).ToUniversalTime();
                var yestEnd = todayStart.AddTicks(-1);

                var todayQ = db.Payments.AsNoTracking().Where(p => p.PaymentStatus == "Paid" && p.PaymentDate >= todayStart && p.PaymentDate <= todayEnd);
                var yestQ = db.Payments.AsNoTracking().Where(p => p.PaymentStatus == "Paid" && p.PaymentDate >= yestStart && p.PaymentDate <= yestEnd);

                var todayAgg = await todayQ.GroupBy(_ => 1).Select(g => new { Total = g.Sum(x => x.Amount), Count = g.Count() }).FirstOrDefaultAsync();
                decimal totalToday = todayAgg?.Total ?? 0m;
                int txToday = todayAgg?.Count ?? 0;
                decimal avgToday = txToday > 0 ? totalToday / txToday : 0m;
                decimal totalYest = await yestQ.SumAsync(x => (decimal?)x.Amount) ?? 0m;
                var (chgText, chgDir, chgPhrase) = FormatChange(totalToday, totalYest);

                var byMethod = await todayQ
                    .GroupBy(p => p.PaymentMethod)
                    .Select(g => new KpiChartPoint { Key = g.Key, Label = g.Key, Value = g.Sum(x => x.Amount) })
                    .OrderByDescending(x => x.Value)
                    .ToListAsync();

                var rows = await todayQ
                    .OrderByDescending(p => p.PaymentDate)
                    .Select(p => new KpiTableRow
                    {
                        EntityId = p.ServiceRequestId,
                        Col1 = "PAY-" + p.PaymentId.ToString("D5"),
                        Col2 = p.PaymentDate.HasValue ? p.PaymentDate.Value.ToLocalTime().ToString("h:mm tt") : "—",
                        Col3 = p.ServiceRequest.Customer.FullName,
                        Col4 = p.PaymentMethod,
                        Col5 = (p.Remarks != null && p.Remarks.Contains("Promo:")) ? p.Remarks : "—",
                        Col6 = FormatPeso(p.Amount)
                    }).ToListAsync();

                string desc =
                    $"Revenue Today measures all paid repair receipts collected on {DateTime.Today:MMM dd, yyyy}. " +
                    $"Today's paid revenue reached {FormatPeso(totalToday)} across {txToday:N0} payment(s) (average {FormatPeso(avgToday)} per payment), which is {chgPhrase} compared to yesterday ({FormatPeso(totalYest)}).";

                return Ok(new KpiDrilldownResponse
                {
                    KpiKey = key,
                    KpiTitle = "Revenue Today",
                    PeriodLabel = DateTime.Today.ToString("MMM dd, yyyy"),
                    BranchLabel = branchLabel,
                    Description = desc,
                    RowActionType = "receipt",
                    SummaryMetrics = new List<KpiMetricItem>
                    {
                        new() { Label = "Revenue Today", Value = FormatPeso(totalToday), ChangeText = chgText, ChangeDirection = chgDir },
                        new() { Label = "vs Yesterday", Value = chgText, ChangeText = FormatPeso(totalYest) + " yesterday", ChangeDirection = chgDir },
                        new() { Label = "Payments Today", Value = txToday.ToString("N0") },
                        new() { Label = "Avg / Payment", Value = FormatPeso(avgToday) }
                    },
                    PrimaryChart = new KpiChartBlock
                    {
                        Title = "Today's Payment Methods",
                        Subtitle = DateTime.Today.ToString("MMM dd, yyyy"),
                        Kind = "Donut",
                        FormatAsCurrency = true,
                        Points = byMethod
                    },
                    Columns = new List<string> { "Receipt", "Time", "Customer", "Method", "Promo", "Total" },
                    Rows = rows
                });
            }

            // 7. MANAGER: LOW STOCK ITEMS
            if (key == "low-stock-items")
            {
                var items = await db.InventoryItems.AsNoTracking()
                    .Where(i => i.IsActive)
                    .OrderBy(i => i.QuantityInStock)
                    .ToListAsync();

                int outOfStock = items.Count(i => i.QuantityInStock <= 0);
                int lowStock = items.Count(i => i.QuantityInStock > 0 && i.QuantityInStock <= i.ReorderLevel);
                int healthy = items.Count(i => i.QuantityInStock > i.ReorderLevel);
                var needRestock = items.Where(i => i.QuantityInStock <= i.ReorderLevel).ToList();

                string desc =
                    $"Low Stock Items monitors active workshop consumables and replacement parts at or below their reorder level. " +
                    $"Out of {items.Count:N0} active inventory item(s), {needRestock.Count:N0} need restocking ({outOfStock:N0} out of stock and {lowStock:N0} low stock), while {healthy:N0} are adequately stocked.";

                return Ok(new KpiDrilldownResponse
                {
                    KpiKey = key,
                    KpiTitle = "Low Stock Items",
                    PeriodLabel = "Current inventory",
                    BranchLabel = branchLabel,
                    Description = desc,
                    RowActionType = "none",
                    SummaryMetrics = new List<KpiMetricItem>
                    {
                        new() { Label = "Needs Restock", Value = needRestock.Count.ToString("N0") },
                        new() { Label = "Out of Stock", Value = outOfStock.ToString("N0") },
                        new() { Label = "Low Stock", Value = lowStock.ToString("N0") },
                        new() { Label = "In Stock", Value = healthy.ToString("N0") }
                    },
                    PrimaryChart = new KpiChartBlock
                    {
                        Title = "Inventory Stock Status",
                        Subtitle = "In stock vs low and out of stock",
                        Kind = "Donut",
                        FormatAsCurrency = false,
                        Points = new List<KpiChartPoint>
                        {
                            new() { Key = "In stock", Label = "In stock", Value = healthy },
                            new() { Key = "Low stock", Label = "Low stock", Value = lowStock },
                            new() { Key = "Out of stock", Label = "Out of stock", Value = outOfStock }
                        }
                    },
                    SecondaryChart = new KpiChartBlock
                    {
                        Title = "Lowest Stock Items",
                        Subtitle = "Current quantity on hand",
                        Kind = "HorizontalBar",
                        FormatAsCurrency = false,
                        Points = items.Take(6).Select(i => new KpiChartPoint { Key = i.ItemName, Label = i.ItemName, Value = i.QuantityInStock }).ToList()
                    },
                    Columns = new List<string> { "Item", "Category", "Type", "In Stock", "Status" },
                    Rows = (needRestock.Count > 0 ? needRestock : items).Select(i => new KpiTableRow
                    {
                        EntityId = i.InventoryItemId,
                        Col1 = i.ItemName,
                        Col2 = i.Category,
                        Col3 = i.ItemType,
                        Col4 = i.QuantityInStock.ToString("N0"),
                        Col5 = i.QuantityInStock <= 0 ? "Out of stock" : (i.QuantityInStock <= i.ReorderLevel ? "Low stock" : "In stock")
                    }).ToList()
                });
            }

            // 8. MANAGER: RETENTION RATE
            {
                var custGroups = await reqCurrQ
                    .GroupBy(r => new { r.CustomerId, r.Customer.FullName })
                    .Select(g => new
                    {
                        g.Key.CustomerId,
                        g.Key.FullName,
                        Orders = g.Count(),
                        TotalSpent = g.Sum(x => x.FinalCost ?? x.EstimatedCost),
                        LastOrder = g.Max(x => x.RequestDate)
                    })
                    .OrderByDescending(x => x.TotalSpent)
                    .ToListAsync();

                int totalCust = custGroups.Count;
                int returningCust = custGroups.Count(x => x.Orders >= 2);
                int newCust = totalCust - returningCust;
                decimal repeatRate = totalCust > 0 ? (returningCust * 100m) / totalCust : 0m;
                decimal totalSpend = custGroups.Sum(x => x.TotalSpent);
                decimal returningRevShare = totalSpend > 0
                    ? (custGroups.Where(x => x.Orders >= 2).Sum(x => x.TotalSpent) * 100m) / totalSpend
                    : 0m;
                decimal ordersPerReturning = returningCust > 0
                    ? (decimal)custGroups.Where(x => x.Orders >= 2).Sum(x => x.Orders) / returningCust
                    : 0m;

                var prevCustGroups = await reqPrevQ
                    .GroupBy(r => r.CustomerId)
                    .Select(g => new { CustomerId = g.Key, Orders = g.Count() })
                    .ToListAsync();
                decimal prevRate = prevCustGroups.Count > 0
                    ? (prevCustGroups.Count(x => x.Orders >= 2) * 100m) / prevCustGroups.Count
                    : 0m;
                var (chgText, chgDir, chgPhrase) = FormatChange(repeatRate, prevRate);

                var loyaltyMap = await db.CustomerLoyalties.AsNoTracking()
                    .Select(l => new { l.CustomerId, l.PointsBalance })
                    .ToDictionaryAsync(l => l.CustomerId, l => l.PointsBalance);

                var todayUtc = DateTime.UtcNow.Date;
                var returningRows = custGroups.Where(x => x.Orders >= 2).Select(c =>
                {
                    int daysSince = Math.Max(0, (int)(todayUtc - c.LastOrder.Date).TotalDays);
                    int pts = loyaltyMap.TryGetValue(c.CustomerId, out var p) ? p : 0;
                    return new KpiTableRow
                    {
                        EntityId = c.CustomerId,
                        DaysSinceLastOrder = daysSince,
                        Col1 = c.FullName,
                        Col2 = c.Orders.ToString("N0"),
                        Col3 = FormatPeso(c.TotalSpent),
                        Col4 = c.LastOrder.ToLocalTime().ToString("MMM dd, yyyy"),
                        Col5 = daysSince.ToString("N0"),
                        Col6 = pts.ToString("N0")
                    };
                }).ToList();

                string desc =
                    $"Retention Rate measures the percentage of repair customers who returned for repeat service in {branchLabel} from {periodLabel}. " +
                    $"The retention rate was {repeatRate:N1}% ({returningCust:N0} returning vs {newCust:N0} new customers), which is {chgPhrase} compared to the previous period, with returning customers generating {returningRevShare:N1}% of service revenue. " +
                    repeatDefinition;

                return Ok(new KpiDrilldownResponse
                {
                    KpiKey = "retention-rate",
                    KpiTitle = "Retention Rate",
                    PeriodLabel = periodLabel,
                    BranchLabel = branchLabel,
                    Description = desc,
                    RepeatDefinition = repeatDefinition,
                    RowActionType = "customer",
                    SupportsInactivityFilter = true,
                    SummaryMetrics = new List<KpiMetricItem>
                    {
                        new() { Label = "Retention Rate", Value = $"{repeatRate:N1}%", ChangeText = chgText, ChangeDirection = chgDir },
                        new() { Label = "Returning / New", Value = $"{returningCust:N0} / {newCust:N0}" },
                        new() { Label = "Requests / Returning", Value = ordersPerReturning.ToString("0.0") },
                        new() { Label = "Returning Rev Share", Value = $"{returningRevShare:N1}%" }
                    },
                    PrimaryChart = new KpiChartBlock
                    {
                        Title = "New vs Returning Customers",
                        Subtitle = periodLabel,
                        Kind = "Donut",
                        FormatAsCurrency = false,
                        Points = new List<KpiChartPoint>
                        {
                            new() { Key = "Returning", Label = "Returning", Value = returningCust },
                            new() { Key = "New", Label = "New", Value = newCust }
                        }
                    },
                    Columns = new List<string> { "Customer", "Requests", "Total spent", "Last visit", "Days since last visit", "Points" },
                    Rows = returningRows
                });
            }
        }

        [HttpGet("admin-revenue-charts")]
        public async Task<IActionResult> GetAdminRevenueCharts(
            int companyId,
            [FromQuery] DateTime? from,
            [FromQuery] DateTime? to,
            [FromQuery] int? branchId)
        {
            var start = (from ?? DateTime.Today.AddDays(-30)).ToUniversalTime();
            var end = (to ?? DateTime.Today.AddDays(1).AddTicks(-1)).ToUniversalTime();
            if (start > end) (start, end) = (end, start);

            await using var db = await _factory.CreateAsync(companyId);

            var paidQ = db.Payments.AsNoTracking()
                .Where(p => p.PaymentStatus == "Paid" && p.PaymentDate >= start && p.PaymentDate <= end);
            if (branchId.HasValue && branchId.Value > 0)
            {
                int bid = branchId.Value;
                paidQ = paidQ.Where(p => p.ServiceRequest.BranchId == bid);
            }

            // 2. Sales by device category (₱)
            var byCategory = await paidQ
                .GroupBy(p => p.ServiceRequest.Device != null && !string.IsNullOrEmpty(p.ServiceRequest.Device.DeviceType)
                    ? p.ServiceRequest.Device.DeviceType
                    : "Other")
                .Select(g => new KpiChartPoint { Key = g.Key, Label = g.Key, Value = g.Sum(x => x.Amount) })
                .OrderByDescending(x => x.Value)
                .ToListAsync();

            // 3. Best vs. lowest-earning services (₱)
            var svcQ = db.RepairRequestServices.AsNoTracking()
                .Where(s => s.ServiceRequest.RequestDate >= start && s.ServiceRequest.RequestDate <= end);
            if (branchId.HasValue && branchId.Value > 0)
            {
                int bid = branchId.Value;
                svcQ = svcQ.Where(s => s.ServiceRequest.BranchId == bid);
            }
            var byService = await svcQ
                .GroupBy(s => s.ServiceType.ServiceName)
                .Select(g => new KpiChartPoint { Key = g.Key, Label = g.Key, Value = g.Sum(x => x.ServiceFee) })
                .OrderByDescending(x => x.Value)
                .ToListAsync();

            // 4. Promo vs. Regular sales (₱)
            decimal promoTotal = await paidQ
                .Where(p => p.Remarks != null && p.Remarks.Contains("Promo:"))
                .SumAsync(p => (decimal?)p.Amount) ?? 0m;
            decimal regularTotal = await paidQ
                .Where(p => p.Remarks == null || !p.Remarks.Contains("Promo:"))
                .SumAsync(p => (decimal?)p.Amount) ?? 0m;
            var promoVsRegular = new List<KpiChartPoint>
            {
                new() { Key = "Regular Sales", Label = "Regular Sales", Value = regularTotal },
                new() { Key = "Promo Sales", Label = "Promo Sales", Value = promoTotal }
            };

            // 5. New vs. Returning Customer Revenue (₱)
            var returningCustomerIds = db.ServiceRequests.AsNoTracking()
                .GroupBy(r => r.CustomerId)
                .Where(g => g.Count() >= 2)
                .Select(g => g.Key);

            decimal returningRev = await paidQ
                .Where(p => returningCustomerIds.Contains(p.ServiceRequest.CustomerId))
                .SumAsync(p => (decimal?)p.Amount) ?? 0m;
            decimal newRev = await paidQ
                .Where(p => !returningCustomerIds.Contains(p.ServiceRequest.CustomerId))
                .SumAsync(p => (decimal?)p.Amount) ?? 0m;

            var byBrand = new List<KpiChartPoint>
            {
                new() { Key = "Returning Customers", Label = "Returning Customers", Value = returningRev },
                new() { Key = "New Customers", Label = "New Customers", Value = newRev }
            };

            return Ok(new AdminRevenueChartsResponse
            {
                SalesByDeviceCategory = byCategory,
                ServicesByRevenue = byService,
                PromoVsRegular = promoVsRegular,
                SalesByDeviceBrand = byBrand
            });
        }

        private static string FormatPeso(decimal value) => "₱" + value.ToString("#,##0.00");

        private static (string Text, string Direction, string Phrase) FormatChange(decimal current, decimal previous)
        {
            if (previous == 0m && current == 0m) return ("No change", "neutral", "unchanged (0.0%)");
            if (previous == 0m) return ("+100.0%", "up", "up 100.0%");
            decimal pct = Math.Round(((current - previous) / previous) * 100m, 1, MidpointRounding.AwayFromZero);
            if (pct == 0.0m) return ("No change", "neutral", "unchanged (0.0%)");
            if (pct > 0m) return ($"▲ +{pct:0.0}%", "up", $"up {pct:0.0}%");
            return ($"▼ {pct:0.0}%", "down", $"down {Math.Abs(pct):0.0}%");
        }
    }

    public sealed class AdminRevenueChartsResponse
    {
        public List<KpiChartPoint> SalesByDeviceCategory { get; set; } = new();
        public List<KpiChartPoint> ServicesByRevenue { get; set; } = new();
        public List<KpiChartPoint> PromoVsRegular { get; set; } = new();
        public List<KpiChartPoint> SalesByDeviceBrand { get; set; } = new();
    }

    public sealed class KpiDrilldownResponse
    {
        public string KpiKey { get; set; } = string.Empty;
        public string KpiTitle { get; set; } = string.Empty;
        public string PeriodLabel { get; set; } = string.Empty;
        public string BranchLabel { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string? RepeatDefinition { get; set; }
        public string RowActionType { get; set; } = "receipt";
        public bool SupportsInactivityFilter { get; set; }
        public List<KpiMetricItem> SummaryMetrics { get; set; } = new();
        public KpiChartBlock? PrimaryChart { get; set; }
        public KpiChartBlock? SecondaryChart { get; set; }
        public KpiChartBlock? TertiaryChart { get; set; }
        public List<string> Columns { get; set; } = new();
        public List<KpiTableRow> Rows { get; set; } = new();
    }

    public sealed class KpiMetricItem
    {
        public string Label { get; set; } = string.Empty;
        public string Value { get; set; } = string.Empty;
        public string? ChangeText { get; set; }
        public string ChangeDirection { get; set; } = "neutral";
    }

    public sealed class KpiChartBlock
    {
        public string Title { get; set; } = string.Empty;
        public string Subtitle { get; set; } = string.Empty;
        public string Kind { get; set; } = "Bar";
        public bool FormatAsCurrency { get; set; }
        public List<KpiChartPoint> Points { get; set; } = new();
    }

    public sealed class KpiChartPoint
    {
        public string Key { get; set; } = string.Empty;
        public string Label { get; set; } = string.Empty;
        public decimal Value { get; set; }
    }

    public sealed class KpiTableRow
    {
        public int EntityId { get; set; }
        public int DaysSinceLastOrder { get; set; }
        public string Col1 { get; set; } = string.Empty;
        public string Col2 { get; set; } = string.Empty;
        public string Col3 { get; set; } = string.Empty;
        public string Col4 { get; set; } = string.Empty;
        public string Col5 { get; set; } = string.Empty;
        public string Col6 { get; set; } = string.Empty;
        public string Col7 { get; set; } = string.Empty;
        public string Col8 { get; set; } = string.Empty;
    }

    public class SalesReportResponse
    {
        public DateTime From { get; set; }
        public DateTime To { get; set; }
        public int TransactionCount { get; set; }
        public decimal TotalSales { get; set; }
        public List<SalesMethodRow> ByPaymentMethod { get; set; } = new();
        public List<SalesTrendRow> DailySales { get; set; } = new();
    }

    public class SalesTrendRow
    {
        public DateTime Date { get; set; }
        public decimal Amount { get; set; }
    }

    public class SalesMethodRow
    {
        public string PaymentMethod { get; set; } = string.Empty;
        public int Transactions { get; set; }
        public decimal Amount { get; set; }
    }

    public class StatusCountRow
    {
        public string Status { get; set; } = string.Empty;
        public int Count { get; set; }
    }
}
