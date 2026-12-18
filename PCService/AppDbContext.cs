using Microsoft.EntityFrameworkCore;
using PCService.Models;

namespace PCService;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<ServiceTicket> ServiceTickets => Set<ServiceTicket>();
}
