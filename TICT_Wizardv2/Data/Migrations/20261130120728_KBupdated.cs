using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TICT_Wizardv2.Data.Migrations
{
    /// <inheritdoc />
    public partial class KBupdated : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Title",
                table: "Knowledgebases",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Title",
                table: "Knowledgebases");
        }
    }
}
