using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TInterestAPI.Migrations;

/// <summary>
/// Removes the obsolete site-owned simulation table.
/// The new simulation journal belongs to Simulation DB and is managed by
/// SimulationService, so the site schema must no longer create or retain it.
/// </summary>
[Microsoft.EntityFrameworkCore.Infrastructure.DbContext(typeof(TInterestAPI.Data.AppDbContext))]
[Migration("20261214090000_RemoveLegacySimulationEvents")]
public partial class RemoveLegacySimulationEvents : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "SimulationEvents");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "SimulationEvents",
            columns: table => new
            {
                EventId = table.Column<Guid>(type: "uuid", nullable: false),
                RunId = table.Column<Guid>(type: "uuid", nullable: false),
                SchemaVersion = table.Column<int>(type: "integer", nullable: false),
                AgentId = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                EventType = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                OccurredAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                PolicyVersion = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                Synthetic = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                CandidateId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: true),
                ImpressionEventId = table.Column<Guid>(type: "uuid", nullable: true),
                Source = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                CandidateSetId = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                Rank = table.Column<int>(type: "integer", nullable: true),
                Score = table.Column<double>(type: "double precision", nullable: true),
                ClusterRankJson = table.Column<string>(type: "jsonb", nullable: true),
                MatchSessionId = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                ApiStatus = table.Column<int>(type: "integer", nullable: true),
                IsMutual = table.Column<bool>(type: "boolean", nullable: true),
                Disliked = table.Column<bool>(type: "boolean", nullable: true),
                DecisionReason = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                Operation = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                HttpStatus = table.Column<int>(type: "integer", nullable: true),
                ErrorCode = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                Retryable = table.Column<bool>(type: "boolean", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SimulationEvents", x => x.EventId);
            });

        migrationBuilder.CreateIndex(
            name: "IX_SimulationEvents_AgentId_OccurredAt",
            table: "SimulationEvents",
            columns: new[] { "AgentId", "OccurredAt" });

        migrationBuilder.CreateIndex(
            name: "IX_SimulationEvents_EventType_OccurredAt",
            table: "SimulationEvents",
            columns: new[] { "EventType", "OccurredAt" });

        migrationBuilder.CreateIndex(
            name: "IX_SimulationEvents_RunId_OccurredAt",
            table: "SimulationEvents",
            columns: new[] { "RunId", "OccurredAt" });
    }
}
