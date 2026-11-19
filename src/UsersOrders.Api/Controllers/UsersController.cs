using Microsoft.AspNetCore.Mvc;
using UsersOrders.Api.Domain;
using UsersOrders.Api.Dtos;
using UsersOrders.Api.Filters;
using UsersOrders.Api.Services;

namespace UsersOrders.Api.Controllers;

// REST: nouns in routes, the HTTP method is the verb
[ApiController]
[Route("api/users")]
public class UsersController(IUserService service) : ControllerBase
{
    [HttpGet]
    public Task<PagedResult<User>> Get([FromQuery] UserFilter filter, CancellationToken ct) =>
        service.GetAsync(filter, ct);

    [HttpGet("{id}")]
    public Task<User> GetById(string id, CancellationToken ct) =>
        service.GetByIdAsync(id, ct);

    [HttpPost]
    public async Task<ActionResult<User>> Create(CreateUserRequest request, CancellationToken ct)
    {
        var user = await service.CreateAsync(request, ct);
        return CreatedAtAction(nameof(GetById), new { id = user.Id }, user);
    }

    [HttpPut("{id}")]
    public Task<User> Update(string id, UpdateUserRequest request, CancellationToken ct) =>
        service.UpdateAsync(id, request, ct);

    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(string id, CancellationToken ct)
    {
        await service.DeleteAsync(id, ct);
        return NoContent();
    }

    // Sub-resource: orders of one user
    [HttpGet("{id}/orders")]
    public Task<PagedResult<Order>> GetOrders(string id, [FromQuery] OrderFilter filter, CancellationToken ct) =>
        service.GetOrdersAsync(id, filter, ct);
}
