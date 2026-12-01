using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TheFit.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddAboutAndTrialFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AboutPhilosophy",
                table: "SiteSettings",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AboutStory",
                table: "SiteSettings",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FacilitiesNote",
                table: "SiteSettings",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "FoundedYear",
                table: "SiteSettings",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Address",
                table: "ContactRequests",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Discipline",
                table: "ContactRequests",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AboutPhilosophy",
                table: "SiteSettings");

            migrationBuilder.DropColumn(
                name: "AboutStory",
                table: "SiteSettings");

            migrationBuilder.DropColumn(
                name: "FacilitiesNote",
                table: "SiteSettings");

            migrationBuilder.DropColumn(
                name: "FoundedYear",
                table: "SiteSettings");

            migrationBuilder.DropColumn(
                name: "Address",
                table: "ContactRequests");

            migrationBuilder.DropColumn(
                name: "Discipline",
                table: "ContactRequests");
        }
    }
}
