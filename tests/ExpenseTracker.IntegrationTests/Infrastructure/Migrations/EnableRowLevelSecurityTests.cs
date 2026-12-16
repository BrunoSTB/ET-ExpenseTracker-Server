using Microsoft.EntityFrameworkCore;

namespace ExpenseTracker.IntegrationTests.Infrastructure.Migrations;

public class EnableRowLevelSecurityTests
{
    private readonly PostgresFixture _postgres;

    public EnableRowLevelSecurityTests(PostgresFixture postgres)
    {
        _postgres = postgres;
    }

    [Fact]
    public async Task Migrate_EveryPublicTable_HasRowLevelSecurityEnabled()
    {
        // Arrange
        await using var context = _postgres.CreateContext();

        // Act
        var tables = await context.Database
            .SqlQueryRaw<PublicTable>(
                """
                SELECT c.relname AS "Name", c.relrowsecurity AS "RowLevelSecurity"
                FROM pg_class c
                JOIN pg_namespace n ON n.oid = c.relnamespace
                WHERE n.nspname = 'public' AND c.relkind IN ('r', 'p')
                """)
            .ToListAsync(TestContext.Current.CancellationToken);

        // Assert
        tables.Select(t => t.Name).Should().Contain(["Users", "RecurringBills", "Bills", "__EFMigrationsHistory"]);
        tables.Where(t => !t.RowLevelSecurity).Select(t => t.Name).Should().BeEmpty();
    }

    private sealed record PublicTable(string Name, bool RowLevelSecurity);
}
