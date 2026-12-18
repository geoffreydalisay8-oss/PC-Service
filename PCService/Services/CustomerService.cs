using PCService.Models;
using System.Collections.Generic;
using System.Linq;

namespace PCService.Services;

public interface ICustomerService
{
    IEnumerable<Customer> GetAll();
    Customer? GetById(int id);
    Customer Create(Customer customer);
}

public class CustomerService : ICustomerService
{
    private readonly AppDbContext _db;
    public CustomerService(AppDbContext db) => _db = db;

    public IEnumerable<Customer> GetAll() => _db.Customers.ToList();

    public Customer? GetById(int id) => _db.Customers.Find(id);

    public Customer Create(Customer customer)
    {
        _db.Customers.Add(customer);
        _db.SaveChanges();
        return customer;
    }
}
