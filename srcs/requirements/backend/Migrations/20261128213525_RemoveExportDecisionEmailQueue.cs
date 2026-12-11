using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace backend.Migrations
{
    /// <inheritdoc />
    public partial class RemoveExportDecisionEmailQueue : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ExportDecisionEmails");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // A rollback recreates the table with an empty queue.
            migrationBuilder.CreateTable(
                name: "ExportDecisionEmails",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Attempts = table.Column<int>(type: "int", nullable: false),
                    Decision = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                    Lease = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    NextAttemptAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    RequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExportDecisionEmails", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ExportDecisionEmails_ExportRequests_RequestId",
                        column: x => x.RequestId,
                        principalTable: "ExportRequests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ExportDecisionEmails_NextAttemptAt",
                table: "ExportDecisionEmails",
                column: "NextAttemptAt");

            migrationBuilder.CreateIndex(
                name: "IX_ExportDecisionEmails_RequestId_Id",
                table: "ExportDecisionEmails",
                columns: new[] { "RequestId", "Id" });
        }
    }
}
