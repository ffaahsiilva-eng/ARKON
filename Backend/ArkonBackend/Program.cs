using System.Security.Cryptography;
using System.Text;
using Npgsql;

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

string connString = Environment.GetEnvironmentVariable("ARKON_POSTGRES_CONN")
    ?? builder.Configuration.GetConnectionString("ArkonPostgres")
    ?? throw new InvalidOperationException("Configure ARKON_POSTGRES_CONN env var.");

app.MapGet("/api/health", () => Results.Ok(new { status = "ok", service = "ArkonBackend" }));

app.MapPost("/api/economy/transaction", async (SaleRequest req) =>
{
    await using var conn = new NpgsqlConnection(connString);
    await conn.OpenAsync();
    await using var tx = await conn.BeginTransactionAsync();

    try
    {
        // Idempotency check
        await using (var dupCmd = new NpgsqlCommand("SELECT 1 FROM transactions WHERE request_id = @rid", conn, tx))
        {
            dupCmd.Parameters.AddWithValue("rid", req.RequestId);
            if (await dupCmd.ExecuteScalarAsync() != null)
            {
                await tx.RollbackAsync();
                return Results.Conflict(new { error = "Duplicate requestId." });
            }
        }

        // Atomic NPC budget + rule validation
        await using var ruleCmd = new NpgsqlCommand(
            @"SELECT unit_price_betacoin, max_buy_quantity, current_bought
              FROM npc_purchasing_rules
              WHERE npc_id = @nid AND item_id = @iid FOR UPDATE", conn, tx);
        ruleCmd.Parameters.AddWithValue("nid", req.NpcId);
        ruleCmd.Parameters.AddWithValue("iid", req.ItemId);

        long unitPrice;
        int maxBuy, curBought;
        await using (var r = await ruleCmd.ExecuteReaderAsync())
        {
            if (!await r.ReadAsync())
            {
                await tx.RollbackAsync();
                return Results.BadRequest(new { error = "Este comerciante não compra esse produto." });
            }
            unitPrice = r.GetInt64(0);
            maxBuy = r.GetInt32(1);
            curBought = r.GetInt32(2);
        }

        if (curBought + req.Quantity > maxBuy)
        {
            await tx.RollbackAsync();
            return Results.BadRequest(new { error = "O comerciante atingiu seu limite de compras." });
        }

        long total = unitPrice * req.Quantity;

        await using (var updWallet = new NpgsqlCommand(
            "UPDATE character_wallet SET beta_coin = beta_coin + @tot, updated_at_utc = NOW() WHERE character_id = @cid", conn, tx))
        {
            updWallet.Parameters.AddWithValue("tot", total);
            updWallet.Parameters.AddWithValue("cid", req.CharacterId);
            await updWallet.ExecuteNonQueryAsync();
        }

        await using (var insTx = new NpgsqlCommand(
            @"INSERT INTO transactions (transaction_id, request_id, character_id, npc_id, item_id, quantity, unit_price_betacoin, total_betacoin, operation_type)
              VALUES (@tid, @rid, @cid, @nid, @iid, @qty, @up, @tot, 'SellToNpc')", conn, tx))
        {
            insTx.Parameters.AddWithValue("tid", Guid.NewGuid());
            insTx.Parameters.AddWithValue("rid", req.RequestId);
            insTx.Parameters.AddWithValue("cid", req.CharacterId);
            insTx.Parameters.AddWithValue("nid", req.NpcId);
            insTx.Parameters.AddWithValue("iid", req.ItemId);
            insTx.Parameters.AddWithValue("qty", req.Quantity);
            insTx.Parameters.AddWithValue("up", unitPrice);
            insTx.Parameters.AddWithValue("tot", total);
            await insTx.ExecuteNonQueryAsync();
        }

        await tx.CommitAsync();
        return Results.Ok(new { success = true, totalBetaCoin = total });
    }
    catch (Exception ex)
    {
        await tx.RollbackAsync();
        return Results.Problem(ex.Message);
    }
});

app.Run("http://localhost:5080");

static string HashPassword(string password)
{
    byte[] salt = RandomNumberGenerator.GetBytes(16);
    byte[] hash = Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(password), salt, 100_000, HashAlgorithmName.SHA256, 32);
    return $"{Convert.ToBase64String(salt)}.{Convert.ToBase64String(hash)}";
}

record SaleRequest(Guid CharacterId, string NpcId, string ItemId, int Quantity, string RequestId);
