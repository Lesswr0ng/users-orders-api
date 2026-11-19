using Microsoft.AspNetCore.Mvc;
using UsersOrders.Api.Domain;
using UsersOrders.Api.Dtos;
using UsersOrders.Api.Filters;
using UsersOrders.Api.Services;

namespace UsersOrders.Api.Controllers;

[ApiController]
[Route("api/orders")]
public class OrdersController(IOrderService service) : ControllerBase
{
    [HttpGet]
    public Task<PagedResult<Order>> Get([FromQuery] OrderFilter filter, CancellationToken ct) =>
        service.GetAsync(filter, ct);

    [HttpGet("{id}")]
    public Task<Order> GetById(string id, CancellationToken ct) =>
        service.GetByIdAsync(id, ct);

    [HttpPost]
    public async Task<ActionResult<Order>> Create(CreateOrderRequest request, CancellationToken ct)
    {
        var order = await service.CreateAsync(request, ct);
        return CreatedAtAction(nameof(GetById), new { id = order.Id }, order);
    }

    [HttpPut("{id}")]
    public Task<Order> Update(string id, UpdateOrderRequest request, CancellationToken ct) =>
        service.UpdateAsync(id, request, ct);

    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(string id, CancellationToken ct)
    {
        await service.DeleteAsync(id, ct);
        return NoContent();
    }
}
