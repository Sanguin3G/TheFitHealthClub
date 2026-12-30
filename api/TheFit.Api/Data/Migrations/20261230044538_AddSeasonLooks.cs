using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TheFit.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddSeasonLooks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Seasons",
                table: "SiteSettings",
                type: "jsonb",
                nullable: true);

            // Nothing changed yet: every look follows the website's defaults.
            migrationBuilder.Sql("""UPDATE "SiteSettings" SET "Seasons" = '[]'::jsonb;""");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Seasons",
                table: "SiteSettings");
        }
    }
}
