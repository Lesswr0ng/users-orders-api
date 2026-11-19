using System.ComponentModel.DataAnnotations;

namespace UsersOrders.Api.Filters;

// GET /api/users?name=ion&city=Chisinau&sortBy=createdAt&desc=true&page=1&pageSize=20
public class UserFilter
{
    public string? Name { get; set; }    // contains, case-insensitive
    public string? Email { get; set; }   // contains, case-insensitive
    public string? City { get; set; }    // exact

    [RegularExpression("^(name|createdAt)$")]
    public string SortBy { get; set; } = "createdAt";
    public bool Desc { get; set; } = true;

    [Range(1, int.MaxValue)]
    public int Page { get; set; } = 1;

    [Range(1, 100)]
    public int PageSize { get; set; } = 20;
}
