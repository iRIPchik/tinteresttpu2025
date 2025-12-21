using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TInterestAPI.Migrations
{
    /// <inheritdoc />
    public partial class _1245dsfag334 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CandidateRankRows");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CandidateRankRows",
                columns: table => new
                {
                    HitsPrimary = table.Column<bool>(type: "boolean", nullable: false),
                    Id = table.Column<string>(type: "text", nullable: true),
                    OverlapCount = table.Column<int>(type: "integer", nullable: false),
                    OverlapWeight = table.Column<float>(type: "real", nullable: false),
                    RoughScore = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                });
        }
    }
}
