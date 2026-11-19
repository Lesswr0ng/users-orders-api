using System.ComponentModel.DataAnnotations;

namespace UsersOrders.Api.Dtos;

public record CreateUserRequest(
    [Required, StringLength(100)] string Name,
    [Required, EmailAddress] string Email,
    [Required, StringLength(100)] string City);

// Version = the version the client last read; mismatch -> 409 Conflict
public record UpdateUserRequest(
    [Required, StringLength(100)] string Name,
    [Required, EmailAddress] string Email,
    [Required, StringLength(100)] string City,
    [Range(0, int.MaxValue)] int Version);
