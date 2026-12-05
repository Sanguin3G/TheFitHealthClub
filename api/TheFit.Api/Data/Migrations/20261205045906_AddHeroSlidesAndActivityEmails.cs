using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TheFit.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddHeroSlidesAndActivityEmails : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "HeroSlideSeconds",
                table: "SiteSettings",
                type: "integer",
                nullable: false,
                defaultValue: 6);

            migrationBuilder.AddColumn<string>(
                name: "HeroSlides",
                table: "SiteSettings",
                type: "jsonb",
                nullable: true);

            // Keep the current cover photo: it becomes the first (and only) slide.
            migrationBuilder.Sql("""
                UPDATE "SiteSettings"
                SET "HeroSlides" = jsonb_build_array(jsonb_build_object('Url', "HeroImageUrl", 'Focus', 'left'))
                WHERE "HeroImageUrl" IS NOT NULL AND "HeroImageUrl" <> '';
                UPDATE "SiteSettings" SET "HeroSlides" = '[]'::jsonb WHERE "HeroSlides" IS NULL;
                """);

            migrationBuilder.DropColumn(
                name: "HeroImageUrl",
                table: "SiteSettings");

            migrationBuilder.AddColumn<string>(
                name: "AccountActivityEmails",
                table: "EmailSettings",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Developer");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "HeroSlideSeconds",
                table: "SiteSettings");

            migrationBuilder.DropColumn(
                name: "HeroSlides",
                table: "SiteSettings");

            migrationBuilder.DropColumn(
                name: "AccountActivityEmails",
                table: "EmailSettings");

            migrationBuilder.AddColumn<string>(
                name: "HeroImageUrl",
                table: "SiteSettings",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);
        }
    }
}
