using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using PCService.infrastracture.data;

namespace PCService.API.Services
{
    public static class BranchAccessHelper
    {
        public static async Task<int?> ResolveEffectiveBranchIdAsync(
            ClaimsPrincipal principal,
            TenantCrmDbContext db,
            int? requestedBranchId)
        {
            if (principal.IsInRole("Admin") || principal.IsInRole("SuperAdmin"))
                return requestedBranchId;

            if (!int.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var userId) || userId <= 0)
                return requestedBranchId;

            var branchId = await db.Users.AsNoTracking()
                .Where(u => u.UserId == userId)
                .Select(u => u.BranchId)
                .FirstOrDefaultAsync();

            return branchId.HasValue && branchId.Value > 0 ? branchId.Value : requestedBranchId;
        }
    }
}
