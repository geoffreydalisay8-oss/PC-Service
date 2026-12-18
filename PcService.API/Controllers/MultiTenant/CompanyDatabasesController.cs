
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PCService.domain.entities;
using PCService.infrastracture.data;

namespace PCService.API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class CompanyDatabasesController : ControllerBase
    {
        private readonly MasterCrmDbContext _context;

        public CompanyDatabasesController(MasterCrmDbContext context)
        {
            _context = context;
        }

        // GET: api/companydatabases
        [HttpGet]
        public async Task<ActionResult<IEnumerable<CompanyDatabase>>> GetCompanyDatabases()
        {
            var databases = await _context.CompanyDatabases
                .AsNoTracking()
                .ToListAsync();

            return Ok(databases);
        }

        // GET: api/companydatabases/1
        [HttpGet("{id}")]
        public async Task<ActionResult<CompanyDatabase>> GetCompanyDatabase(int id)
        {
            var database = await _context.CompanyDatabases
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.CompanyDatabaseId == id);

            if (database == null)
            {
                return NotFound();
            }

            return Ok(database);
        }

        // POST: api/companydatabases
        [HttpPost]
        public async Task<ActionResult<CompanyDatabase>> CreateCompanyDatabase(
            CompanyDatabase companyDatabase)
        {
            var companyExists = await _context.Companies
                .AnyAsync(x => x.CompanyId == companyDatabase.CompanyId);

            if (!companyExists)
            {
                return BadRequest("Company does not exist.");
            }

            companyDatabase.CompanyDatabaseId = 0;
            companyDatabase.Company = null;

            _context.CompanyDatabases.Add(companyDatabase);

            await _context.SaveChangesAsync();

            return CreatedAtAction(
                nameof(GetCompanyDatabase),
                new { id = companyDatabase.CompanyDatabaseId },
                companyDatabase
            );
        }
    }
}
