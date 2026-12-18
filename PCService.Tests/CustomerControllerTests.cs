using Microsoft.AspNetCore.Mvc.Testing;
using System.Net.Http.Json;
using Xunit;
using PCService.Models;

namespace PCService.Tests;

public class CustomerControllerTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient _client;

    public CustomerControllerTests(WebApplicationFactory<Program> factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task GetAll_ReturnsEmptyListInitially()
    {
        var response = await _client.GetAsync("/api/Customer");
        response.EnsureSuccessStatusCode();
        var customers = await response.Content.ReadFromJsonAsync<List<Customer>>();
        Assert.NotNull(customers);
        Assert.Empty(customers);
    }

    [Fact]
    public async Task CreateCustomer_ReturnsCreatedAndCanBeFetched()
    {
        var newCustomer = new Customer { Name = "John Doe", Email = "john@example.com", Phone = "123-456" };
        var postResponse = await _client.PostAsJsonAsync("/api/Customer", newCustomer);
        Assert.Equal(System.Net.HttpStatusCode.Created, postResponse.StatusCode);
        var created = await postResponse.Content.ReadFromJsonAsync<Customer>();
        Assert.NotNull(created);
        Assert.Equal(newCustomer.Name, created!.Name);

        var getResponse = await _client.GetAsync($"/api/Customer/{created.Id}");
        getResponse.EnsureSuccessStatusCode();
        var fetched = await getResponse.Content.ReadFromJsonAsync<Customer>();
        Assert.NotNull(fetched);
        Assert.Equal(created.Id, fetched!.Id);
    }
}
