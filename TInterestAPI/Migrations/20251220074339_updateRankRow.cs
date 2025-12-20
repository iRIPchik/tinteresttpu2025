using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TInterestAPI.Migrations
{
    /// <inheritdoc />
    public partial class updateRankRow : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "HitsPrimary",
                table: "CandidateRankRows",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "OverlapCount",
                table: "CandidateRankRows",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<float>(
                name: "OverlapWeight",
                table: "CandidateRankRows",
                type: "real",
                nullable: false,
                defaultValue: 0f);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "HitsPrimary",
                table: "CandidateRankRows");

            migrationBuilder.DropColumn(
                name: "OverlapCount",
                table: "CandidateRankRows");

            migrationBuilder.DropColumn(
                name: "OverlapWeight",
                table: "CandidateRankRows");
        }
    }
}
