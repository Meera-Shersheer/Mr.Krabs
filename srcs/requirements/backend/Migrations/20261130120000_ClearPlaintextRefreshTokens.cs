using backend.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace backend.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261130120000_ClearPlaintextRefreshTokens")]
public sealed class ClearPlaintextRefreshTokens : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            UPDATE [AspNetUsers]
            SET [RefreshToken] = NULL, [RefreshTokenExpiryTime] = SYSUTCDATETIME()
            WHERE [RefreshToken] IS NOT NULL;
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Revoked refresh credentials cannot be restored.
    }
}
