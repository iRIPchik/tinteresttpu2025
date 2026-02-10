using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TInterestAPI.Migrations
{
    /// <inheritdoc />
    public partial class AddAvatarFocalPoint : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<double>(
                name: "FocalPointX",
                table: "UserAvatars",
                type: "double precision",
                nullable: false,
                defaultValue: 0.5);

            migrationBuilder.AddColumn<double>(
                name: "FocalPointY",
                table: "UserAvatars",
                type: "double precision",
                nullable: false,
                defaultValue: 0.22);

            migrationBuilder.AddCheckConstraint(
                name: "CK_UserAvatars_FocalPointX_Range",
                table: "UserAvatars",
                sql: "\"FocalPointX\" >= 0 AND \"FocalPointX\" <= 1");

            migrationBuilder.AddCheckConstraint(
                name: "CK_UserAvatars_FocalPointY_Range",
                table: "UserAvatars",
                sql: "\"FocalPointY\" >= 0 AND \"FocalPointY\" <= 1");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_UserAvatars_FocalPointX_Range",
                table: "UserAvatars");

            migrationBuilder.DropCheckConstraint(
                name: "CK_UserAvatars_FocalPointY_Range",
                table: "UserAvatars");

            migrationBuilder.DropColumn(
                name: "FocalPointX",
                table: "UserAvatars");

            migrationBuilder.DropColumn(
                name: "FocalPointY",
                table: "UserAvatars");
        }
    }
}
