using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable
namespace backend.Migrations
{
    /// <inheritdoc />
    public partial class AddImportedRecordMappings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
         
            migrationBuilder.CreateTable(
                name: "ImportedRecordMappings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    SourceNamespace = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    EntityType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    SourceRecordId = table.Column<int>(type: "int", nullable: false),
                    DestinationRecordId = table.Column<int>(type: "int", nullable: false),
                    ContentHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ImportedRecordMappings", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ImportedRecordMappings_UserId_SourceNamespace_EntityType_SourceRecordId",
                table: "ImportedRecordMappings",
                columns: new[] { "UserId", "SourceNamespace", "EntityType", "SourceRecordId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ImportedRecordMappings");

        }
    }
}
