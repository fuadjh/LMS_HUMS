using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using ReusableAccess.Infrastructure.Persistence;

const string Target = "20261217100000_AddExamBankFoundation";
const string Baseline = "20261211160000_AddStudyMediaAndDiscussion";
if (args.Length is < 2 or > 3 || args.Length == 3 && args[2] != "apply-after-backup")
    return Fail("Specify the verified SQL server name and exact database name; apply requires explicit confirmation.");
try
{
    await using var db = new ApplicationDbContextDesignTimeFactory().CreateDbContext([]);
    if (db.Database.HasPendingModelChanges()) return Fail("EF model differs from snapshot. Do not apply this update.");
    var known = db.Database.GetMigrations().ToArray();
    if (known.Length < 2 || known[^2] != Baseline || known[^1] != Target)
        return Fail("Migration chain differs from the release manifest.");
    await db.Database.OpenConnectionAsync();
    var first = await Read();
    if (!string.Equals(first.Server,args[0],StringComparison.OrdinalIgnoreCase) ||
        !string.Equals(first.Database,args[1],StringComparison.Ordinal))
        return Fail("Connected server or database does not match the verified target; no changes made.");
    Console.WriteLine($"Target: {first.Server} / {first.Database}");
    var applied = (await db.Database.GetAppliedMigrationsAsync()).ToHashSet(StringComparer.Ordinal);
    if (known[..^1].Any(x => !applied.Contains(x)) || applied.Except(known,StringComparer.Ordinal).Any() || !first.StudyColumn)
        return Fail("Existing schema/history is not the verified baseline. Do not edit migration history or add columns manually.");
    if (applied.Contains(Target))
    {
        if (!first.TableQ || !first.TableGrant || !first.ExamColumns) return Fail("History says applied, but the exam schema is missing or incomplete.");
        Console.WriteLine("Already applied. No changes made."); return 0;
    }
    if (first.TableQ || first.TableGrant)
        return Fail("Exam tables already exist without the expected migration. No changes made.");
    if (args.Length == 2) { Console.WriteLine("Preflight passed. Migration is pending; no changes made."); return 0; }

    await db.GetService<IMigrator>().MigrateAsync(Target);
    var final = await Read();
    if (!final.TableQ || !final.TableGrant || !final.ExamColumns || !(await db.Database.GetAppliedMigrationsAsync()).Contains(Target))
        return Fail("Post-update verification failed. Keep the API offline and review the database before retrying.");
    Console.WriteLine($"Migration applied and verified: {Target}");
    return 0;

    async Task<(string Server,string Database,bool StudyColumn,bool TableQ,bool TableGrant,bool ExamColumns)> Read()
    {
        await using var command = db.Database.GetDbConnection().CreateCommand();
        command.CommandTimeout = 20;
        command.CommandText = """
            SELECT CONVERT(nvarchar(128), SERVERPROPERTY('ServerName')), DB_NAME(),
                   CAST(CASE WHEN COL_LENGTH(N'lms.LearningMaterial',N'InlineImageId') IS NOT NULL THEN 1 ELSE 0 END AS bit),
                   CAST(CASE WHEN OBJECT_ID(N'lms.ExamBankQuestion',N'U') IS NOT NULL THEN 1 ELSE 0 END AS bit),
                   CAST(CASE WHEN OBJECT_ID(N'lms.ExamStaffGrant',N'U') IS NOT NULL THEN 1 ELSE 0 END AS bit),
                   CAST(CASE WHEN COL_LENGTH(N'lms.ExamBankQuestion',N'ProtectedBody') = -1
                              AND COL_LENGTH(N'lms.ExamBankQuestion',N'ProtectedAnswer') = -1
                              AND COL_LENGTH(N'lms.ExamStaffGrant',N'Role') = 4 THEN 1 ELSE 0 END AS bit);
            """;
        await using var row = await command.ExecuteReaderAsync();
        if (!await row.ReadAsync() || row.IsDBNull(0)) throw new InvalidOperationException("SQL target unavailable.");
        return (row.GetString(0),row.GetString(1),row.GetBoolean(2),row.GetBoolean(3),row.GetBoolean(4),row.GetBoolean(5));
    }
}
catch (Microsoft.Data.SqlClient.SqlException ex) { return Fail($"SQL verification/update stopped (SQL error {ex.Number}). Check local logs; do not share credentials."); }
catch (Exception ex) { return Fail($"Upgrade tool stopped ({ex.GetType().Name}). Verify configuration and migration in the test environment."); }

static int Fail(string message) { Console.Error.WriteLine(message); return 1; }
