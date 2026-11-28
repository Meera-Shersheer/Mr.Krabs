using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace backend.Migrations
{
    /// <inheritdoc />
    public partial class EnforceProtectedBackupNamespaces : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddCheckConstraint(
                name: "CK_ImportedRecordMappings_SourceNamespaceHmacV1",
                table: "ImportedRecordMappings",
                sql: "DATALENGTH(SourceNamespace) = 144\nAND LEFT(SourceNamespace, 8) COLLATE Latin1_General_100_BIN2 = N'hmac-v1:'\nAND SUBSTRING(SourceNamespace, 9, 64) COLLATE Latin1_General_100_BIN2 NOT LIKE N'%[^0-9A-F]%'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_ImportedRecordMappings_SourceNamespaceHmacV1",
                table: "ImportedRecordMappings");
        }
    }
}
