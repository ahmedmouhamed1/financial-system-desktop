using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinanceApp.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddLedgerSequence : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Sequence",
                table: "ClientLedgerEntries",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateIndex(
                name: "IX_ClientLedgerEntries_ClientId_Sequence",
                table: "ClientLedgerEntries",
                columns: new[] { "ClientId", "Sequence" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ClientLedgerEntries_ClientId_Sequence",
                table: "ClientLedgerEntries");

            migrationBuilder.DropColumn(
                name: "Sequence",
                table: "ClientLedgerEntries");
        }
    }
}
