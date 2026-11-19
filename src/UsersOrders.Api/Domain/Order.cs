using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace UsersOrders.Api.Domain;

public class Order
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string Id { get; set; } = null!;

    // Reference to users._id (stored as ObjectId)
    [BsonRepresentation(BsonType.ObjectId)]
    public string UserId { get; set; } = null!;

    public string Product { get; set; } = null!;
    public int Quantity { get; set; }

    [BsonRepresentation(BsonType.Decimal128)]
    public decimal UnitPrice { get; set; }

    // Stored (not computed on read) so it can be filtered and indexed
    [BsonRepresentation(BsonType.Decimal128)]
    public decimal Total { get; set; }

    public OrderStatus Status { get; set; }
    public DateTime CreatedAt { get; set; }

    // Optimistic concurrency: incremented on every update
    public int Version { get; set; }
}

public enum OrderStatus
{
    Pending,
    Paid,
    Shipped,
    Cancelled
}
