using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace backend.Migrations
{
    /// <inheritdoc />
    public partial class New : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_SavingGoalContributions_AspNetUsers_ApplicationUserId",
                table: "SavingGoalContributions");

            migrationBuilder.DropIndex(
                name: "IX_WorkspaceInvitations_WorkspaceId",
                table: "WorkspaceInvitations");

            migrationBuilder.DropIndex(
                name: "IX_SavingGoals_WorkspaceId",
                table: "SavingGoals");

            migrationBuilder.DropIndex(
                name: "IX_Categories_WorkspaceId",
                table: "Categories");

            migrationBuilder.DropIndex(
                name: "IX_Budgets_WorkspaceId",
                table: "Budgets");

            migrationBuilder.RenameColumn(
                name: "ApplicationUserId",
                table: "SavingGoalContributions",
                newName: "CreatedByUserId");

            migrationBuilder.RenameIndex(
                name: "IX_SavingGoalContributions_ApplicationUserId",
                table: "SavingGoalContributions",
                newName: "IX_SavingGoalContributions_CreatedByUserId");

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "Workspaces",
                type: "rowversion",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "WorkspaceMembers",
                type: "rowversion",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AlterColumn<string>(
                name: "InviteeEmail",
                table: "WorkspaceInvitations",
                type: "nvarchar(450)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "WorkspaceInvitations",
                type: "rowversion",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "Transactions",
                type: "rowversion",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                table: "SavingGoals",
                type: "nvarchar(450)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                table: "Categories",
                type: "nvarchar(450)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "Categories",
                type: "rowversion",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "Budgets",
                type: "rowversion",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.CreateIndex(
                name: "IX_WorkspaceInvitations_WorkspaceId_InviteeEmail",
                table: "WorkspaceInvitations",
                columns: new[] { "WorkspaceId", "InviteeEmail" },
                unique: true,
                filter: "[Status] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_SavingGoals_WorkspaceId_Name",
                table: "SavingGoals",
                columns: new[] { "WorkspaceId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Categories_WorkspaceId_Name",
                table: "Categories",
                columns: new[] { "WorkspaceId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Budgets_WorkspaceId_CategoryId_Date",
                table: "Budgets",
                columns: new[] { "WorkspaceId", "CategoryId", "Date" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_SavingGoalContributions_AspNetUsers_CreatedByUserId",
                table: "SavingGoalContributions",
                column: "CreatedByUserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_SavingGoalContributions_AspNetUsers_CreatedByUserId",
                table: "SavingGoalContributions");

            migrationBuilder.DropIndex(
                name: "IX_WorkspaceInvitations_WorkspaceId_InviteeEmail",
                table: "WorkspaceInvitations");

            migrationBuilder.DropIndex(
                name: "IX_SavingGoals_WorkspaceId_Name",
                table: "SavingGoals");

            migrationBuilder.DropIndex(
                name: "IX_Categories_WorkspaceId_Name",
                table: "Categories");

            migrationBuilder.DropIndex(
                name: "IX_Budgets_WorkspaceId_CategoryId_Date",
                table: "Budgets");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "Workspaces");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "WorkspaceMembers");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "WorkspaceInvitations");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "Transactions");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "Categories");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "Budgets");

            migrationBuilder.RenameColumn(
                name: "CreatedByUserId",
                table: "SavingGoalContributions",
                newName: "ApplicationUserId");

            migrationBuilder.RenameIndex(
                name: "IX_SavingGoalContributions_CreatedByUserId",
                table: "SavingGoalContributions",
                newName: "IX_SavingGoalContributions_ApplicationUserId");

            migrationBuilder.AlterColumn<string>(
                name: "InviteeEmail",
                table: "WorkspaceInvitations",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(450)");

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                table: "SavingGoals",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(450)");

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                table: "Categories",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(450)");

            migrationBuilder.CreateIndex(
                name: "IX_WorkspaceInvitations_WorkspaceId",
                table: "WorkspaceInvitations",
                column: "WorkspaceId");

            migrationBuilder.CreateIndex(
                name: "IX_SavingGoals_WorkspaceId",
                table: "SavingGoals",
                column: "WorkspaceId");

            migrationBuilder.CreateIndex(
                name: "IX_Categories_WorkspaceId",
                table: "Categories",
                column: "WorkspaceId");

            migrationBuilder.CreateIndex(
                name: "IX_Budgets_WorkspaceId",
                table: "Budgets",
                column: "WorkspaceId");

            migrationBuilder.AddForeignKey(
                name: "FK_SavingGoalContributions_AspNetUsers_ApplicationUserId",
                table: "SavingGoalContributions",
                column: "ApplicationUserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id");
        }
    }
}
