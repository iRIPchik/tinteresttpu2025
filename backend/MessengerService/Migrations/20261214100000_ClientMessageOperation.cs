using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MessengerService.Migrations
{
    /// <inheritdoc />
    public partial class ClientMessageOperation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ClientOperationId",
                table: "Messages",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Messages_SenderId_ClientOperationId",
                table: "Messages",
                columns: new[] { "SenderId", "ClientOperationId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Messages_SenderId_ClientOperationId",
                table: "Messages");

            migrationBuilder.DropColumn(
                name: "ClientOperationId",
                table: "Messages");
        }
    }
}
