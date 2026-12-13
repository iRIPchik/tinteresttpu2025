using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using TInterestAPI.Data;

#nullable disable

namespace TInterestAPI.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261127110000_AddSimulationEventV2Fields")]
public sealed class AddSimulationEventV2Fields : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>("CausationEventId", "SimulationEvents", type: "uuid", nullable: true);
        migrationBuilder.AddColumn<Guid>("ConversationId", "SimulationEvents", type: "uuid", nullable: true);
        migrationBuilder.AddColumn<Guid>("MessageId", "SimulationEvents", type: "uuid", nullable: true);
        migrationBuilder.AddColumn<string>("AgentSnapshotId", "SimulationEvents", type: "character varying(128)", maxLength: 128, nullable: true);
        migrationBuilder.AddColumn<string>("CandidateSnapshotId", "SimulationEvents", type: "character varying(128)", maxLength: 128, nullable: true);
        migrationBuilder.AddColumn<string>("ModelId", "SimulationEvents", type: "character varying(128)", maxLength: 128, nullable: true);
        migrationBuilder.AddColumn<string>("PromptVersion", "SimulationEvents", type: "character varying(64)", maxLength: 64, nullable: true);
        migrationBuilder.AddColumn<bool>("UsedFallback", "SimulationEvents", type: "boolean", nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn("CausationEventId", "SimulationEvents");
        migrationBuilder.DropColumn("ConversationId", "SimulationEvents");
        migrationBuilder.DropColumn("MessageId", "SimulationEvents");
        migrationBuilder.DropColumn("AgentSnapshotId", "SimulationEvents");
        migrationBuilder.DropColumn("CandidateSnapshotId", "SimulationEvents");
        migrationBuilder.DropColumn("ModelId", "SimulationEvents");
        migrationBuilder.DropColumn("PromptVersion", "SimulationEvents");
        migrationBuilder.DropColumn("UsedFallback", "SimulationEvents");
    }
}
