namespace UsersOrders.Api.Data;

public class MongoSettings
{
    public string ConnectionString { get; set; } = null!;
    public string Database { get; set; } = null!;

    // Tag of the replica set member this API instance reads from ("1", "2", "3").
    // Empty = default read preference (primary).
    public string? ReadNodeTag { get; set; }
}
