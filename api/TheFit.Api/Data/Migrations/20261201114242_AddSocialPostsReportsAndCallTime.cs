using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace TheFit.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddSocialPostsReportsAndCallTime : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "PreferredTime",
                table: "ContactRequests",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ReportSettings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false),
                    Recipients = table.Column<List<string>>(type: "text[]", nullable: false),
                    WeeklyEnabled = table.Column<bool>(type: "boolean", nullable: false),
                    WeeklyDay = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    MonthlyEnabled = table.Column<bool>(type: "boolean", nullable: false),
                    MonthlyDay = table.Column<int>(type: "integer", nullable: false),
                    SendHour = table.Column<int>(type: "integer", nullable: false),
                    IncludeEnquiries = table.Column<bool>(type: "boolean", nullable: false),
                    IncludeReviews = table.Column<bool>(type: "boolean", nullable: false),
                    IncludeSchedule = table.Column<bool>(type: "boolean", nullable: false),
                    IncludeAlertsAndReports = table.Column<bool>(type: "boolean", nullable: false),
                    IncludeContentChecklist = table.Column<bool>(type: "boolean", nullable: false),
                    AttachSpreadsheet = table.Column<bool>(type: "boolean", nullable: false),
                    LastWeeklySentOn = table.Column<DateOnly>(type: "date", nullable: true),
                    LastMonthlySentOn = table.Column<DateOnly>(type: "date", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReportSettings", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SocialPosts",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Platform = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    Category = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    Url = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    ThumbnailUrl = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    PublishedOn = table.Column<DateOnly>(type: "date", nullable: true),
                    IsPinned = table.Column<bool>(type: "boolean", nullable: false),
                    IsEvent = table.Column<bool>(type: "boolean", nullable: false),
                    EventDate = table.Column<DateOnly>(type: "date", nullable: true),
                    EventEndDate = table.Column<DateOnly>(type: "date", nullable: true),
                    SortOrder = table.Column<int>(type: "integer", nullable: false),
                    IsVisible = table.Column<bool>(type: "boolean", nullable: false),
                    NeedsConfirmation = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Summary = table.Column<string>(type: "jsonb", nullable: true),
                    Title = table.Column<string>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SocialPosts", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SocialPosts_IsVisible_IsPinned_PublishedOn",
                table: "SocialPosts",
                columns: new[] { "IsVisible", "IsPinned", "PublishedOn" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ReportSettings");

            migrationBuilder.DropTable(
                name: "SocialPosts");

            migrationBuilder.DropColumn(
                name: "PreferredTime",
                table: "ContactRequests");
        }
    }
}
