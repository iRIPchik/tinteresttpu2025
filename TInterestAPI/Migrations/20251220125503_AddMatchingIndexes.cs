using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TInterestAPI.Migrations
{
    /// <inheritdoc />
    public partial class AddMatchingIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // ВАЖНО: имя таблицы/колонки ровно как в БД: "OnboardingAnswers" и "SelectedOptionIds"
            migrationBuilder.Sql(@"
        CREATE INDEX IF NOT EXISTS ""IX_OnboardingAnswers_SelectedOptionIds_gin""
        ON ""OnboardingAnswers""
        USING GIN (""SelectedOptionIds"");
    ");

            // (опционально) если у вас реально используется фильтр по ViewedAt без ViewerId:
            // migrationBuilder.Sql(@"
            //     CREATE INDEX IF NOT EXISTS ""IX_ProfileViews_ViewedAt""
            //     ON ""ProfileViews"" (""ViewedAt"");
            // ");

            // Остальные индексы (B-Tree) EF создаст сам из OnModelCreating,
            // если они там описаны и попали в миграцию.
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
        DROP INDEX IF EXISTS ""IX_OnboardingAnswers_SelectedOptionIds_gin"";
    ");

            // migrationBuilder.Sql(@"DROP INDEX IF EXISTS ""IX_ProfileViews_ViewedAt"";");
        }

    }
}
