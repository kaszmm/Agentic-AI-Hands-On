// ★ Step 13 (Session 9): GetOrderStatus from a real Postgres table instead of step 11's Dictionary.
// Plain SQL through Npgsql (already here for pgvector), no EF. The model sees the same tool name and description.
//   Container: docker run -d --name orders-db -p 5433:5432 -e POSTGRES_PASSWORD=postgres -e POSTGRES_DB=orders postgres:17
//   Live demo: change a row and ask again, e.g.
//   docker exec orders-db psql -U postgres -d orders -c "UPDATE orders SET status='delivered', detail='left at the door' WHERE id=1001"
using System.ComponentModel;
using Npgsql;

public sealed class OrdersDb(NpgsqlDataSource db)
{
    [Description("Gets the live status of ONE customer order: where it is, the rider, and the time it will arrive. Needs the order number.")]
    public async Task<string> GetOrderStatus([Description("The order number, for example 1001")] int orderId)
    {
        await using var cmd = db.CreateCommand("SELECT items, restaurant, status, detail FROM orders WHERE id = $1");
        cmd.Parameters.Add(new() { Value = orderId });                 // a parameter, never string-built SQL: the model chose this number
        await using var row = await cmd.ExecuteReaderAsync();
        return await row.ReadAsync()
            ? $"Order {orderId} ({row.GetString(0)}, {row.GetString(1)}): {row.GetString(2)}. {row.GetString(3)}"
            : $"No order with number {orderId}.";
    }

    // Called once from Program.cs: create the table and the 4 demo orders if they aren't there yet.
    // A missing container must not stop the other steps, so failure is only a warning.
    public static async Task SeedAsync(WebApplication app)
    {
        try
        {
            await app.Services.GetRequiredService<NpgsqlDataSource>().CreateCommand(Seed).ExecuteNonQueryAsync();
        }
        catch (Exception e) when (e is NpgsqlException or System.Net.Sockets.SocketException)
        {
            app.Logger.LogWarning("Orders DB not reachable, step 13's GetOrderStatus will fail until it is: {Message}", e.Message);
        }
    }

    const string Seed = """
        CREATE TABLE IF NOT EXISTS orders (
            id         int PRIMARY KEY,
            items      text NOT NULL,
            restaurant text NOT NULL,
            status     text NOT NULL,
            detail     text NOT NULL);
        INSERT INTO orders VALUES
            (1001, '2 x Margherita',     'Pizza Roma',  'out for delivery',                 'Rider Sam, about 12 minutes away.'),
            (1002, 'Chicken burger meal','Burger Barn', 'delivered at 19:42',               'Left at the door.'),
            (1003, 'Pad thai',           'Thai Garden', 'cancelled by the restaurant at 18:05', 'Refund of 14.50 started.'),
            (1004, 'Sushi set',          'Tokyo Bites', 'the restaurant is preparing it',   'Arrives 20:30 to 20:45.')
        ON CONFLICT (id) DO NOTHING;
        """;
}
