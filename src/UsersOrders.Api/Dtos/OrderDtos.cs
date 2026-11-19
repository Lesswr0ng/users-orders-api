using System.ComponentModel.DataAnnotations;
using UsersOrders.Api.Domain;

namespace UsersOrders.Api.Dtos;

public record CreateOrderRequest(
    [Required] string UserId,
    [Required, StringLength(100)] string Product,
    [Range(1, 1000)] int Quantity,
    [Range(0.01, 1_000_000)] decimal UnitPrice);

// Version = the version the client last read; mismatch -> 409 Conflict
public record UpdateOrderRequest(
    [Required, StringLength(100)] string Product,
    [Range(1, 1000)] int Quantity,
    [Range(0.01, 1_000_000)] decimal UnitPrice,
    OrderStatus Status,
    [Range(0, int.MaxValue)] int Version);
