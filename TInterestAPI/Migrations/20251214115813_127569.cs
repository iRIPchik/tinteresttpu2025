using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TInterestAPI.Migrations
{
    /// <inheritdoc />
    public partial class _127569 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CandidateRankRows",
                columns: table => new
                {
                    Id = table.Column<string>(type: "text", nullable: true),
                    RoughScore = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CandidateRankRows");
        }
    }
}
