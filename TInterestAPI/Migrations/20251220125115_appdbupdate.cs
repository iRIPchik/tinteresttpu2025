using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TInterestAPI.Migrations
{
    /// <inheritdoc />
    public partial class appdbupdate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ProfileViews_ViewerId",
                table: "ProfileViews");

            migrationBuilder.DropIndex(
                name: "IX_ProfileViews_ViewerId_ViewedAt",
                table: "ProfileViews");

            migrationBuilder.CreateIndex(
                name: "IX_UserClusters_ClusterId_UserId",
                table: "UserClusters",
                columns: new[] { "ClusterId", "UserId" });

            migrationBuilder.CreateIndex(
                name: "IX_OnboardingAnswers_SelectedOptionIds",
                table: "OnboardingAnswers",
                column: "SelectedOptionIds")
                .Annotation("Npgsql:IndexMethod", "gin");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_UserClusters_ClusterId_UserId",
                table: "UserClusters");

            migrationBuilder.DropIndex(
                name: "IX_OnboardingAnswers_SelectedOptionIds",
                table: "OnboardingAnswers");

            migrationBuilder.CreateIndex(
                name: "IX_ProfileViews_ViewerId",
                table: "ProfileViews",
                column: "ViewerId");

            migrationBuilder.CreateIndex(
                name: "IX_ProfileViews_ViewerId_ViewedAt",
                table: "ProfileViews",
                columns: new[] { "ViewerId", "ViewedAt" });
        }
    }
}
