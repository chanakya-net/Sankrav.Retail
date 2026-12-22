using Microsoft.EntityFrameworkCore;
using Npgsql;
using Sankrav.Retail.Infrastructure.Data;

namespace Sankrav.Retail.Integration.Tests;

[Collection(IntegrationTestGroup.Name)]
public sealed class AccountCutoverTests(PostgreSqlTestFixture fixture)
{
    [Fact]
    public async Task MigratedDatabaseHasNoLocalMerchantCredentials()
    {
        await using var lease = await fixture.AcquireDatabaseAsync();
        await using var connection = new NpgsqlConnection(lease.MigratorConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT table_name || '.' || column_name FROM information_schema.columns
            WHERE table_schema='public'
              AND (table_name IN ('email_ownership_challenges','identity_mail','identity_sms','phone_challenges','password_reset_tokens')
                OR (table_name='users' AND column_name IN ('password_hash','is_phone_verified','phone_verified_at',
                    'pending_invitation_email','account_deletion_requested_at'))
                OR (table_name='shop_invitations' AND column_name IN ('pending_user_id','token_hash')))
            """;
        Assert.Null(await command.ExecuteScalarAsync());
    }

    [Fact]
    public async Task CutoverRefusesPopulatedDatabaseAndPreservesItsRows()
    {
        await using var lease = await fixture.AcquireDatabaseAsync();
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(lease.MigratorConnectionString)
            .UseSnakeCaseNamingConvention()
            .Options;
        await using var db = new ApplicationDbContext(options);
        await db.Database.MigrateAsync("AddAccountFederation");
        await db.Database.ExecuteSqlRawAsync("""
            INSERT INTO users(id,email,first_name,last_name,is_email_verified,created_at)
            VALUES(gen_random_uuid(),'existing@example.test','Existing','Owner',true,now())
            """);

        var refused = await Assert.ThrowsAsync<PostgresException>(() => db.Database.MigrateAsync());
        Assert.Contains("requires an empty users table", refused.MessageText);
        Assert.Equal(1, await db.Users.CountAsync());
        Assert.Contains(await db.Database.GetPendingMigrationsAsync(),
            migration => migration.EndsWith("_RetireMerchantCredentials", StringComparison.Ordinal));
    }
}
