using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TheFit.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddNotificationRules : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "DefaultsBootstrapped",
                table: "EmailSettings",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "DevAlertCooldownHours",
                table: "EmailSettings",
                type: "integer",
                nullable: false,
                defaultValue: 6);

            migrationBuilder.AddColumn<int>(
                name: "EnquiryDailyInstantCap",
                table: "EmailSettings",
                type: "integer",
                nullable: false,
                defaultValue: 5);

            migrationBuilder.AddColumn<string>(
                name: "EnquiryEmailMode",
                table: "EmailSettings",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Immediate");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "LastReviewReminderAt",
                table: "EmailSettings",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "QuietEndHour",
                table: "EmailSettings",
                type: "integer",
                nullable: false,
                defaultValue: 7);

            migrationBuilder.AddColumn<bool>(
                name: "QuietHoursEnabled",
                table: "EmailSettings",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<int>(
                name: "QuietStartHour",
                table: "EmailSettings",
                type: "integer",
                nullable: false,
                defaultValue: 21);

            migrationBuilder.AddColumn<int>(
                name: "ReviewCooldownDays",
                table: "EmailSettings",
                type: "integer",
                nullable: false,
                defaultValue: 7);

            migrationBuilder.AddColumn<int>(
                name: "ReviewMinCount",
                table: "EmailSettings",
                type: "integer",
                nullable: false,
                defaultValue: 5);

            migrationBuilder.AddColumn<bool>(
                name: "ReviewReminderEnabled",
                table: "EmailSettings",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<int>(
                name: "ReviewWaitDays",
                table: "EmailSettings",
                type: "integer",
                nullable: false,
                defaultValue: 7);

            migrationBuilder.AddColumn<bool>(
                name: "SecurityNotifyDeveloper",
                table: "EmailSettings",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "SecurityNotifyOwner",
                table: "EmailSettings",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "EmailedAt",
                table: "ContactRequests",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "LastEmailedAt",
                table: "Alerts",
                type: "timestamp with time zone",
                nullable: true);

            // Historical enquiries were already emailed at submission time under the old rules.
            migrationBuilder.Sql("UPDATE \"ContactRequests\" SET \"EmailedAt\" = \"CreatedAt\" WHERE \"EmailedAt\" IS NULL;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DefaultsBootstrapped",
                table: "EmailSettings");

            migrationBuilder.DropColumn(
                name: "DevAlertCooldownHours",
                table: "EmailSettings");

            migrationBuilder.DropColumn(
                name: "EnquiryDailyInstantCap",
                table: "EmailSettings");

            migrationBuilder.DropColumn(
                name: "EnquiryEmailMode",
                table: "EmailSettings");

            migrationBuilder.DropColumn(
                name: "LastReviewReminderAt",
                table: "EmailSettings");

            migrationBuilder.DropColumn(
                name: "QuietEndHour",
                table: "EmailSettings");

            migrationBuilder.DropColumn(
                name: "QuietHoursEnabled",
                table: "EmailSettings");

            migrationBuilder.DropColumn(
                name: "QuietStartHour",
                table: "EmailSettings");

            migrationBuilder.DropColumn(
                name: "ReviewCooldownDays",
                table: "EmailSettings");

            migrationBuilder.DropColumn(
                name: "ReviewMinCount",
                table: "EmailSettings");

            migrationBuilder.DropColumn(
                name: "ReviewReminderEnabled",
                table: "EmailSettings");

            migrationBuilder.DropColumn(
                name: "ReviewWaitDays",
                table: "EmailSettings");

            migrationBuilder.DropColumn(
                name: "SecurityNotifyDeveloper",
                table: "EmailSettings");

            migrationBuilder.DropColumn(
                name: "SecurityNotifyOwner",
                table: "EmailSettings");

            migrationBuilder.DropColumn(
                name: "EmailedAt",
                table: "ContactRequests");

            migrationBuilder.DropColumn(
                name: "LastEmailedAt",
                table: "Alerts");
        }
    }
}
