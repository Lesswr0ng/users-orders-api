using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using MongoDB.Bson;
using UsersOrders.Api.Domain;
using UsersOrders.Api.Dtos;

namespace UsersOrders.IntegrationTests;

// Real HTTP requests -> controllers -> services -> MongoDB + Redis (in Docker)
[Collection(ApiCollection.Name)]
public class ApiTests(ApiFactory factory)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly HttpClient _client = factory.CreateClient();

    // Unique email per call, so tests don't collide on the unique index
    private async Task<User> CreateUserAsync(string city = "Chisinau")
    {
        var response = await _client.PostAsJsonAsync("/api/users",
            new CreateUserRequest("Test User", $"{Guid.NewGuid():N}@example.com", city));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<User>(Json))!;
    }

    // 1. POST then GET by id returns the same user
    [Fact]
    public async Task CreateUser_ThenGetById_ReturnsSameUser()
    {
        var created = await CreateUserAsync();

        var fetched = await _client.GetFromJsonAsync<User>($"/api/users/{created.Id}", Json);

        Assert.NotNull(fetched);
        Assert.Equal(created.Email, fetched.Email);
        Assert.Equal(0, fetched.Version);
    }

    // 2. Filter by city returns only users from that city
    [Fact]
    public async Task GetUsers_FilteredByCity_ReturnsOnlyThatCity()
    {
        var city = $"City-{Guid.NewGuid():N}";
        await CreateUserAsync(city);
        await CreateUserAsync(city);
        await CreateUserAsync("Balti");

        var page = await _client.GetFromJsonAsync<PagedResult<User>>($"/api/users?city={city}", Json);

        Assert.NotNull(page);
        Assert.Equal(2, page.TotalCount);
        Assert.All(page.Items, u => Assert.Equal(city, u.City));
    }

    // 3. Optimistic concurrency: second update with the old version gets 409
    [Fact]
    public async Task UpdateUser_WithStaleVersion_ReturnsConflict()
    {
        var user = await CreateUserAsync();
        var update = new UpdateUserRequest("Renamed", user.Email, "Cahul", Version: 0);

        var first = await _client.PutAsJsonAsync($"/api/users/{user.Id}", update);
        var second = await _client.PutAsJsonAsync($"/api/users/{user.Id}", update);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
    }

    // 4. Order for an unknown user -> 400; for a real user -> 201 with computed total
    [Fact]
    public async Task CreateOrder_ValidatesUserAndComputesTotal()
    {
        var unknownUser = ObjectId.GenerateNewId().ToString();
        var rejected = await _client.PostAsJsonAsync("/api/orders",
            new CreateOrderRequest(unknownUser, "Monitor", 2, 4299m));
        Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);

        var user = await CreateUserAsync();
        var created = await _client.PostAsJsonAsync("/api/orders",
            new CreateOrderRequest(user.Id, "Monitor", 2, 4299m));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);

        var order = await created.Content.ReadFromJsonAsync<Order>(Json);
        Assert.Equal(8598m, order!.Total);
        Assert.Equal(OrderStatus.Pending, order.Status);
    }

    // 5. Deleting a user also deletes his orders (transaction) and clears them from the cache
    [Fact]
    public async Task DeleteUser_AlsoDeletesHisOrders()
    {
        var user = await CreateUserAsync();
        var orderResponse = await _client.PostAsJsonAsync("/api/orders",
            new CreateOrderRequest(user.Id, "Mouse", 1, 249.5m));
        var order = (await orderResponse.Content.ReadFromJsonAsync<Order>(Json))!;

        var delete = await _client.DeleteAsync($"/api/users/{user.Id}");

        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/users/{user.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/orders/{order.Id}")).StatusCode);
    }
}
