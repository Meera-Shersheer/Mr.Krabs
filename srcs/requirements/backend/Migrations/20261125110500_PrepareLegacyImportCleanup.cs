using backend.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace backend.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261125110500_PrepareLegacyImportCleanup")]
public sealed class PrepareLegacyImportCleanup : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Clear retired tracking rows before the original constraint checks legacy values.
        migrationBuilder.Sql("""
            IF OBJECT_ID(N'dbo.ImportedRecordMappings', N'U') IS NOT NULL
                AND NOT EXISTS (
                    SELECT 1 FROM [dbo].[__EFMigrationsHistory]
                    WHERE [MigrationId] = N'20261125110519_EnforceProtectedBackupNamespaces'
                )
                DELETE FROM [dbo].[ImportedRecordMappings];
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        throw new NotSupportedException("The retired tracking rows cannot be recovered by rolling back the schema.");
    }
}
