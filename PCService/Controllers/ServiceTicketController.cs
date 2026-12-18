using Microsoft.AspNetCore.Mvc;
using PCService.Models;
using PCService.Services;

namespace PCService.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ServiceTicketController : ControllerBase
{
    private readonly IServiceTicketService _ticketService;

    public ServiceTicketController(IServiceTicketService ticketService)
    {
        _ticketService = ticketService;
    }

    [HttpGet]
    public ActionResult<IEnumerable<ServiceTicket>> GetAll()
    {
        return Ok(_ticketService.GetAll());
    }

    [HttpGet("{id}")]
    public ActionResult<ServiceTicket> GetById(int id)
    {
        var ticket = _ticketService.GetById(id);
        if (ticket == null) return NotFound();
        return Ok(ticket);
    }

    [HttpPost]
    public ActionResult<ServiceTicket> Create(ServiceTicket ticket)
    {
        var created = _ticketService.Create(ticket);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }
}
