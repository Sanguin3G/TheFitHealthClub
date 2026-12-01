using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TheFit.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddPageTitle : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "PageTitle",
                table: "SiteSettings",
                type: "jsonb",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PageTitle",
                table: "SiteSettings");
        }
    }
}
