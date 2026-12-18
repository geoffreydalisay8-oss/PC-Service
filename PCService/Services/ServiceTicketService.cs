using PCService.Models;
using System.Collections.Generic;
using System.Linq;

namespace PCService.Services;

public interface IServiceTicketService
{
    IEnumerable<ServiceTicket> GetAll();
    ServiceTicket? GetById(int id);
    ServiceTicket Create(ServiceTicket ticket);
}

public class ServiceTicketService : IServiceTicketService
{
    private readonly AppDbContext _db;
    public ServiceTicketService(AppDbContext db) => _db = db;

    public IEnumerable<ServiceTicket> GetAll() => _db.ServiceTickets.ToList();

    public ServiceTicket? GetById(int id) => _db.ServiceTickets.Find(id);

    public ServiceTicket Create(ServiceTicket ticket)
    {
        _db.ServiceTickets.Add(ticket);
        _db.SaveChanges();
        return ticket;
    }
}
