using VereinMember.Data.EntityConfigurations;
using VereinMember.Services.Encryption;
using VereinMember.Tests.Fixtures;

namespace VereinMember.Tests.Integration;

[Collection("StaticMembershipState")]
public sealed class SqlServerPersistenceTests : IClassFixture<SqlServerDatabaseFixture>
{
    private readonly SqlServerDatabaseFixture _database;

    public SqlServerPersistenceTests(SqlServerDatabaseFixture database)
    {
        _database = database;
    }

    [SqlServerFact]
    public async Task AppliesMembershipMigrationsAndCreatesCoreTables()
    {
        await using var context = _database.CreateContext();

        (await context.Database.GetAppliedMigrationsAsync()).Should().NotBeEmpty();
        (await context.Database.GetPendingMigrationsAsync()).Should().BeEmpty();

        await context.Database.OpenConnectionAsync();
        try
        {
            await using var command = context.Database.GetDbConnection().CreateCommand();
            command.CommandText =
                "SELECT COUNT(*) FROM INFORMATION_SCHEMA.TABLES " +
                "WHERE TABLE_SCHEMA = 'Membership' AND TABLE_NAME = 'Member'";

            Convert.ToInt32(await command.ExecuteScalarAsync()).Should().Be(1);
        }
        finally
        {
            await context.Database.CloseConnectionAsync();
        }
    }

    [SqlServerFact]
    public async Task PersistsEncryptedBankDetailsAndLoadsThemWithTheSameKey()
    {
        MembershipEncryption.Initialize(new AesEncryptionService(TestEncryptionKey.Value));

        const string iban = "DE89370400440532013000";
        const string bic = "COBADEFFXXX";

        int memberId;
        await using (var writeContext = _database.CreateContext())
        {
            var fee = new MembershipFee
            {
                Name = "Integration Adult",
                Amount = 1m,
                Interval = FeeInterval.Yearly,
                Category = FeeCategory.Adult,
                IsDefault = true
            };
            writeContext.MembershipFees.Add(fee);
            await writeContext.SaveChangesAsync();

            var member = new Member
            {
                FirstName = "SQL",
                LastName = "Integration",
                Email = $"sql-integration-{Guid.NewGuid():N}@example.test",
                BirthDate = new DateTime(1990, 1, 1),
                BankIban = iban,
                BankBic = bic,
                MembershipFeeId = fee.Id,
                Status = MemberStatus.Active,
                JoinedAt = DateTime.UtcNow,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow,
                CreatedBy = "integration-test"
            };

            writeContext.Members.Add(member);
            await writeContext.SaveChangesAsync();
            memberId = member.Id;
        }

        string storedIban;
        string storedBic;
        await using (var inspectContext = _database.CreateContext())
        {
            await inspectContext.Database.OpenConnectionAsync();
            try
            {
                await using var command = inspectContext.Database.GetDbConnection().CreateCommand();
                command.CommandText =
                    "SELECT [BankIban], [BankBic] FROM [Membership].[Member] WHERE [Id] = @id";
                var idParameter = command.CreateParameter();
                idParameter.ParameterName = "@id";
                idParameter.Value = memberId;
                command.Parameters.Add(idParameter);

                await using var reader = await command.ExecuteReaderAsync();
                (await reader.ReadAsync()).Should().BeTrue();
                storedIban = reader.GetString(0);
                storedBic = reader.GetString(1);
            }
            finally
            {
                await inspectContext.Database.CloseConnectionAsync();
            }
        }

        storedIban.Should().NotBe(iban);
        storedBic.Should().NotBe(bic);

        // A new encryption service instance represents a later application start.
        MembershipEncryption.Initialize(new AesEncryptionService(TestEncryptionKey.Value));

        await using var readContext = _database.CreateContext();
        var loaded = await readContext.Members.AsNoTracking().SingleAsync(member => member.Id == memberId);

        loaded.BankIban.Should().Be(iban);
        loaded.BankBic.Should().Be(bic);
    }
}
