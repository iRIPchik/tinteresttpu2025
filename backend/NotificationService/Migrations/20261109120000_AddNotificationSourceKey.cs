using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using NotificationService.Data;

#nullable disable

namespace NotificationService.Migrations;

[DbContext(typeof(NotificationDbContext))]
[Migration("20261109120000_AddNotificationSourceKey")]
public partial class AddNotificationSourceKey : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "SourceKey",
            table: "Notifications",
            type: "text",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_Notifications_SourceKey",
            table: "Notifications",
            column: "SourceKey",
            unique: true,
            filter: "\"SourceKey\" IS NOT NULL");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_Notifications_SourceKey",
            table: "Notifications");

        migrationBuilder.DropColumn(
            name: "SourceKey",
            table: "Notifications");
    }
}
