using Microsoft.AspNetCore.Mvc;
using PCService.Models;
using PCService.Services;

namespace PCService.Controllers;

[ApiController]
[Route("api/[controller]")]
public class CustomerController : ControllerBase
{
    private readonly ICustomerService _customerService;

    public CustomerController(ICustomerService customerService)
    {
        _customerService = customerService;
    }

    [HttpGet]
    public ActionResult<IEnumerable<Customer>> GetAll()
    {
        return Ok(_customerService.GetAll());
    }

    [HttpGet("{id}")]
    public ActionResult<Customer> GetById(int id)
    {
        var cust = _customerService.GetById(id);
        if (cust == null) return NotFound();
        return Ok(cust);
    }

    [HttpPost]
    public ActionResult<Customer> Create(Customer customer)
    {
        var created = _customerService.Create(customer);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }
}
