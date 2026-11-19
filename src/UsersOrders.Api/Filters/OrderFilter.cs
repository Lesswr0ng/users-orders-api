using System.ComponentModel.DataAnnotations;
using UsersOrders.Api.Domain;

namespace UsersOrders.Api.Filters;

// GET /api/orders?status=Paid&minTotal=500&maxTotal=5000&from=2026-10-01&sortBy=total&desc=true
public class OrderFilter
{
    public string? UserId { get; set; }
    public OrderStatus? Status { get; set; }
    public string? Product { get; set; }   // contains, case-insensitive
    public decimal? MinTotal { get; set; }
    public decimal? MaxTotal { get; set; }
    public DateTime? From { get; set; }     // createdAt >= from
    public DateTime? To { get; set; }       // createdAt <= to

    [RegularExpression("^(createdAt|total)$")]
    public string SortBy { get; set; } = "createdAt";
    public bool Desc { get; set; } = true;

    [Range(1, int.MaxValue)]
    public int Page { get; set; } = 1;

    [Range(1, 100)]
    public int PageSize { get; set; } = 20;
}
