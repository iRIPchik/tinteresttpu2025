using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TInterestAPI.Migrations
{
    /// <inheritdoc />
    public partial class AddIndex_OnboardingAnswers_QuestionId : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
        CREATE INDEX IF NOT EXISTS ""IX_OnboardingAnswers_QuestionId""
        ON ""OnboardingAnswers"" (""QuestionId"");
    ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
        DROP INDEX IF EXISTS ""IX_OnboardingAnswers_QuestionId"";
    ");
        }
    }
}
