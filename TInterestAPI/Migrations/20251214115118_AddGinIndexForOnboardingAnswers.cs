using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TInterestAPI.Migrations
{
    /// <inheritdoc />
    public partial class AddGinIndexForOnboardingAnswers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
CREATE INDEX IF NOT EXISTS ""IX_OnboardingAnswers_SelectedOptionIds_GIN""
ON ""OnboardingAnswers"" USING GIN (""SelectedOptionIds"");
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
DROP INDEX IF EXISTS ""IX_OnboardingAnswers_SelectedOptionIds_GIN"";
");

        }
    }
}
