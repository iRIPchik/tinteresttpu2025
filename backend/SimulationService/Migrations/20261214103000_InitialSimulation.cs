using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SimulationService.Migrations
{
    /// <inheritdoc />
    public partial class InitialSimulation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "simulation_runs",
                columns: table => new
                {
                    run_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    model_id = table.Column<string>(type: "text", nullable: false),
                    model_provider = table.Column<string>(type: "text", nullable: false),
                    virtual_now = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    last_sequence = table.Column<long>(type: "bigint", nullable: false),
                    tokens_reserved = table.Column<long>(type: "bigint", nullable: false),
                    token_budget = table.Column<long>(type: "bigint", nullable: false),
                    tokens_used = table.Column<long>(type: "bigint", nullable: false),
                    manifest_json = table.Column<string>(type: "jsonb", nullable: false),
                    checkpoint_json = table.Column<string>(type: "jsonb", nullable: true),
                    started_at_wall = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    completed_at_wall = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    updated_at_wall = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_simulation_runs", x => x.run_id);
                    table.CheckConstraint("ck_SimulationRun_status", "status IN ('created','running','pause_requested','pausing','paused','paused_provider','resuming','completed','failed','cancelled')");
                    table.CheckConstraint("ck_tokens", "token_budget > 0 AND tokens_used >= 0 AND tokens_reserved >= 0");
                });

            migrationBuilder.CreateTable(
                name: "simulation_agents",
                columns: table => new
                {
                    agent_id = table.Column<Guid>(type: "uuid", nullable: false),
                    run_id = table.Column<Guid>(type: "uuid", nullable: false),
                    site_user_id = table.Column<string>(type: "text", nullable: false),
                    persona_json = table.Column<string>(type: "jsonb", nullable: false),
                    lifecycle_status = table.Column<string>(type: "text", nullable: false),
                    current_goal = table.Column<string>(type: "text", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_simulation_agents", x => x.agent_id);
                    table.UniqueConstraint("AK_simulation_agents_run_id_agent_id", x => new { x.run_id, x.agent_id });
                    table.CheckConstraint("ck_SimulationAgent_lifecycle_status", "lifecycle_status IN ('registered','ready','disabled','deleted')");
                    table.ForeignKey(
                        name: "FK_simulation_agents_simulation_runs_run_id",
                        column: x => x.run_id,
                        principalTable: "simulation_runs",
                        principalColumn: "run_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "agent_credentials",
                columns: table => new
                {
                    agent_id = table.Column<Guid>(type: "uuid", nullable: false),
                    secret_ref = table.Column<string>(type: "text", nullable: false),
                    auth_status = table.Column<string>(type: "text", nullable: false),
                    token_expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    last_auth_error = table.Column<string>(type: "text", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_agent_credentials", x => x.agent_id);
                    table.ForeignKey(
                        name: "FK_agent_credentials_simulation_agents_agent_id",
                        column: x => x.agent_id,
                        principalTable: "simulation_agents",
                        principalColumn: "agent_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "agent_states",
                columns: table => new
                {
                    agent_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false),
                    behavior_state = table.Column<string>(type: "text", nullable: false),
                    state_json = table.Column<string>(type: "jsonb", nullable: false),
                    coefficients_json = table.Column<string>(type: "jsonb", nullable: false),
                    updated_at_virtual = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_agent_states", x => x.agent_id);
                    table.CheckConstraint("ck_AgentState_behavior_state", "behavior_state IN ('active','idle','pause_search','pause_platform','left','deleted')");
                    table.CheckConstraint("ck_version", "version > 0");
                    table.ForeignKey(
                        name: "FK_agent_states_simulation_agents_agent_id",
                        column: x => x.agent_id,
                        principalTable: "simulation_agents",
                        principalColumn: "agent_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "contact_memories",
                columns: table => new
                {
                    agent_id = table.Column<Guid>(type: "uuid", nullable: false),
                    contact_key = table.Column<string>(type: "text", nullable: false),
                    site_user_id = table.Column<string>(type: "text", nullable: false),
                    relationship_json = table.Column<string>(type: "jsonb", nullable: false),
                    summary_json = table.Column<string>(type: "jsonb", nullable: false),
                    last_seen_virtual = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_contact_memories", x => new { x.agent_id, x.contact_key });
                    table.ForeignKey(
                        name: "FK_contact_memories_simulation_agents_agent_id",
                        column: x => x.agent_id,
                        principalTable: "simulation_agents",
                        principalColumn: "agent_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "agent_memories",
                columns: table => new
                {
                    memory_id = table.Column<Guid>(type: "uuid", nullable: false),
                    agent_id = table.Column<Guid>(type: "uuid", nullable: false),
                    source_event_id = table.Column<Guid>(type: "uuid", nullable: true),
                    contact_key = table.Column<string>(type: "text", nullable: true),
                    memory_type = table.Column<string>(type: "text", nullable: false),
                    importance_score = table.Column<decimal>(type: "numeric", nullable: false),
                    content_json = table.Column<string>(type: "jsonb", nullable: false),
                    created_at_virtual = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_agent_memories", x => x.memory_id);
                    table.CheckConstraint("ck_importance", "importance_score BETWEEN 0 AND 1");
                    table.ForeignKey(
                        name: "FK_agent_memories_contact_memories_agent_id_contact_key",
                        columns: x => new { x.agent_id, x.contact_key },
                        principalTable: "contact_memories",
                        principalColumns: new[] { "agent_id", "contact_key" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_agent_memories_simulation_agents_agent_id",
                        column: x => x.agent_id,
                        principalTable: "simulation_agents",
                        principalColumn: "agent_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "api_call_logs",
                columns: table => new
                {
                    api_call_id = table.Column<Guid>(type: "uuid", nullable: false),
                    event_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tool_name = table.Column<string>(type: "text", nullable: false),
                    status = table.Column<string>(type: "text", nullable: false),
                    http_status = table.Column<int>(type: "integer", nullable: true),
                    operation_id = table.Column<string>(type: "text", nullable: false),
                    idempotency_key = table.Column<string>(type: "text", nullable: false),
                    attempt_no = table.Column<int>(type: "integer", nullable: false),
                    requested_at_wall = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    details_json = table.Column<string>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_api_call_logs", x => x.api_call_id);
                    table.CheckConstraint("ck_api_attempt", "attempt_no > 0");
                    table.CheckConstraint("ck_ApiCallLog_status", "status IN ('started','succeeded','rejected','failed','unknown','reconciled')");
                });

            migrationBuilder.CreateTable(
                name: "decision_rounds",
                columns: table => new
                {
                    round_id = table.Column<Guid>(type: "uuid", nullable: false),
                    session_id = table.Column<Guid>(type: "uuid", nullable: false),
                    round_number = table.Column<int>(type: "integer", nullable: false),
                    consensus_status = table.Column<string>(type: "text", nullable: false),
                    summary_json = table.Column<string>(type: "jsonb", nullable: false),
                    started_at_virtual = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    completed_at_virtual = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_decision_rounds", x => x.round_id);
                    table.UniqueConstraint("AK_decision_rounds_session_id_round_id", x => new { x.session_id, x.round_id });
                    table.CheckConstraint("ck_round", "round_number > 0");
                });

            migrationBuilder.CreateTable(
                name: "decision_sessions",
                columns: table => new
                {
                    session_id = table.Column<Guid>(type: "uuid", nullable: false),
                    run_id = table.Column<Guid>(type: "uuid", nullable: false),
                    agent_id = table.Column<Guid>(type: "uuid", nullable: false),
                    trigger_event_id = table.Column<Guid>(type: "uuid", nullable: false),
                    scope = table.Column<string>(type: "text", nullable: false),
                    queue_event_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<string>(type: "text", nullable: false),
                    context_json = table.Column<string>(type: "jsonb", nullable: false),
                    debate_required = table.Column<bool>(type: "boolean", nullable: true),
                    first_role = table.Column<string>(type: "text", nullable: true),
                    requested_role = table.Column<string>(type: "text", nullable: true),
                    selected_action = table.Column<string>(type: "text", nullable: true),
                    uncertainty = table.Column<double>(type: "double precision", nullable: true),
                    result_json = table.Column<string>(type: "jsonb", nullable: true),
                    next_check_at_virtual = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    started_at_virtual = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    completed_at_virtual = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_decision_sessions", x => x.session_id);
                    table.UniqueConstraint("AK_decision_sessions_run_id_agent_id_session_id", x => new { x.run_id, x.agent_id, x.session_id });
                    table.UniqueConstraint("AK_decision_sessions_run_id_session_id", x => new { x.run_id, x.session_id });
                    table.CheckConstraint("ck_DecisionSession_status", "status IN ('created','collecting','deliberating','awaiting_observation','ready_to_execute','completed','rejected','failed','stale')");
                    table.CheckConstraint("ck_uncertainty", "uncertainty BETWEEN 0 AND 1");
                    table.ForeignKey(
                        name: "FK_decision_sessions_simulation_agents_run_id_agent_id",
                        columns: x => new { x.run_id, x.agent_id },
                        principalTable: "simulation_agents",
                        principalColumns: new[] { "run_id", "agent_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_decision_sessions_simulation_runs_run_id",
                        column: x => x.run_id,
                        principalTable: "simulation_runs",
                        principalColumn: "run_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "model_calls",
                columns: table => new
                {
                    call_id = table.Column<Guid>(type: "uuid", nullable: false),
                    session_id = table.Column<Guid>(type: "uuid", nullable: false),
                    round_id = table.Column<Guid>(type: "uuid", nullable: true),
                    step = table.Column<int>(type: "integer", nullable: false),
                    role_name = table.Column<string>(type: "text", nullable: false),
                    provider_id = table.Column<string>(type: "text", nullable: false),
                    model_id = table.Column<string>(type: "text", nullable: false),
                    status = table.Column<string>(type: "text", nullable: false),
                    attempt_no = table.Column<int>(type: "integer", nullable: false),
                    confidence = table.Column<double>(type: "double precision", nullable: true),
                    input_tokens = table.Column<int>(type: "integer", nullable: false),
                    output_tokens = table.Column<int>(type: "integer", nullable: false),
                    reserved_tokens = table.Column<int>(type: "integer", nullable: false),
                    latency_ms = table.Column<int>(type: "integer", nullable: false),
                    provider_request_id = table.Column<string>(type: "text", nullable: true),
                    manifest_id = table.Column<string>(type: "text", nullable: false),
                    prompt_version = table.Column<string>(type: "text", nullable: false),
                    tool_schema_version = table.Column<string>(type: "text", nullable: false),
                    request_json = table.Column<string>(type: "jsonb", nullable: false),
                    response_json = table.Column<string>(type: "jsonb", nullable: true),
                    error_json = table.Column<string>(type: "jsonb", nullable: true),
                    created_at_wall = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_model_calls", x => x.call_id);
                    table.CheckConstraint("ck_call", "attempt_no > 0 AND (confidence IS NULL OR confidence BETWEEN 0 AND 1)");
                    table.CheckConstraint("ck_ModelCall_status", "status IN ('pending','running','completed','invalid_response','provider_error','rate_limited','cancelled')");
                    table.ForeignKey(
                        name: "FK_model_calls_decision_rounds_session_id_round_id",
                        columns: x => new { x.session_id, x.round_id },
                        principalTable: "decision_rounds",
                        principalColumns: new[] { "session_id", "round_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_model_calls_decision_sessions_session_id",
                        column: x => x.session_id,
                        principalTable: "decision_sessions",
                        principalColumn: "session_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "simulation_events",
                columns: table => new
                {
                    event_id = table.Column<Guid>(type: "uuid", nullable: false),
                    run_id = table.Column<Guid>(type: "uuid", nullable: false),
                    agent_id = table.Column<Guid>(type: "uuid", nullable: true),
                    session_id = table.Column<Guid>(type: "uuid", nullable: true),
                    causation_event_id = table.Column<Guid>(type: "uuid", nullable: true),
                    sequence_no = table.Column<long>(type: "bigint", nullable: false),
                    event_type = table.Column<string>(type: "text", nullable: false),
                    occurred_at_virtual = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    occurred_at_wall = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    payload_json = table.Column<string>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_simulation_events", x => x.event_id);
                    table.UniqueConstraint("AK_simulation_events_run_id_event_id", x => new { x.run_id, x.event_id });
                    table.ForeignKey(
                        name: "FK_simulation_events_decision_sessions_run_id_agent_id_session~",
                        columns: x => new { x.run_id, x.agent_id, x.session_id },
                        principalTable: "decision_sessions",
                        principalColumns: new[] { "run_id", "agent_id", "session_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_simulation_events_simulation_agents_run_id_agent_id",
                        columns: x => new { x.run_id, x.agent_id },
                        principalTable: "simulation_agents",
                        principalColumns: new[] { "run_id", "agent_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_simulation_events_simulation_events_run_id_causation_event_~",
                        columns: x => new { x.run_id, x.causation_event_id },
                        principalTable: "simulation_events",
                        principalColumns: new[] { "run_id", "event_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_simulation_events_simulation_runs_run_id",
                        column: x => x.run_id,
                        principalTable: "simulation_runs",
                        principalColumn: "run_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "queue_events",
                columns: table => new
                {
                    queue_event_id = table.Column<Guid>(type: "uuid", nullable: false),
                    agent_id = table.Column<Guid>(type: "uuid", nullable: false),
                    causation_event_id = table.Column<Guid>(type: "uuid", nullable: true),
                    event_type = table.Column<string>(type: "text", nullable: false),
                    scheduled_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    virtual_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    attempt_count = table.Column<int>(type: "integer", nullable: false),
                    lease_until = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    claimed_by = table.Column<string>(type: "text", nullable: true),
                    last_error_json = table.Column<string>(type: "jsonb", nullable: true),
                    idempotency_key = table.Column<string>(type: "text", nullable: false),
                    payload_json = table.Column<string>(type: "jsonb", nullable: false),
                    created_at_wall = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at_wall = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_queue_events", x => x.queue_event_id);
                    table.CheckConstraint("ck_lease", "status NOT IN ('claimed','running') OR (lease_until IS NOT NULL AND claimed_by IS NOT NULL)");
                    table.CheckConstraint("ck_QueueEvent_status", "status IN ('pending','claimed','running','completed','retry_scheduled','failed','cancelled','interrupted')");
                    table.ForeignKey(
                        name: "FK_queue_events_simulation_agents_agent_id",
                        column: x => x.agent_id,
                        principalTable: "simulation_agents",
                        principalColumn: "agent_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_queue_events_simulation_events_causation_event_id",
                        column: x => x.causation_event_id,
                        principalTable: "simulation_events",
                        principalColumn: "event_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_agent_memories_agent_id_contact_key",
                table: "agent_memories",
                columns: new[] { "agent_id", "contact_key" });

            migrationBuilder.CreateIndex(
                name: "IX_agent_memories_agent_id_created_at_virtual",
                table: "agent_memories",
                columns: new[] { "agent_id", "created_at_virtual" });

            migrationBuilder.CreateIndex(
                name: "IX_agent_memories_source_event_id",
                table: "agent_memories",
                column: "source_event_id");

            migrationBuilder.CreateIndex(
                name: "IX_api_call_logs_event_id_attempt_no",
                table: "api_call_logs",
                columns: new[] { "event_id", "attempt_no" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_api_call_logs_operation_id_attempt_no",
                table: "api_call_logs",
                columns: new[] { "operation_id", "attempt_no" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_contact_memories_agent_id_last_seen_virtual",
                table: "contact_memories",
                columns: new[] { "agent_id", "last_seen_virtual" });

            migrationBuilder.CreateIndex(
                name: "IX_contact_memories_agent_id_site_user_id",
                table: "contact_memories",
                columns: new[] { "agent_id", "site_user_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_decision_rounds_session_id_round_number",
                table: "decision_rounds",
                columns: new[] { "session_id", "round_number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_decision_sessions_agent_id_started_at_virtual",
                table: "decision_sessions",
                columns: new[] { "agent_id", "started_at_virtual" });

            migrationBuilder.CreateIndex(
                name: "IX_decision_sessions_queue_event_id",
                table: "decision_sessions",
                column: "queue_event_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_decision_sessions_run_id_trigger_event_id",
                table: "decision_sessions",
                columns: new[] { "run_id", "trigger_event_id" });

            migrationBuilder.CreateIndex(
                name: "IX_model_calls_provider_id_created_at_wall",
                table: "model_calls",
                columns: new[] { "provider_id", "created_at_wall" });

            migrationBuilder.CreateIndex(
                name: "IX_model_calls_session_id_created_at_wall",
                table: "model_calls",
                columns: new[] { "session_id", "created_at_wall" });

            migrationBuilder.CreateIndex(
                name: "IX_model_calls_session_id_round_id",
                table: "model_calls",
                columns: new[] { "session_id", "round_id" });

            migrationBuilder.CreateIndex(
                name: "IX_model_calls_session_id_step_attempt_no",
                table: "model_calls",
                columns: new[] { "session_id", "step", "attempt_no" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_queue_events_agent_id",
                table: "queue_events",
                column: "agent_id",
                unique: true,
                filter: "status IN ('claimed','running')");

            migrationBuilder.CreateIndex(
                name: "IX_queue_events_agent_id_idempotency_key",
                table: "queue_events",
                columns: new[] { "agent_id", "idempotency_key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_queue_events_agent_id_status_scheduled_at",
                table: "queue_events",
                columns: new[] { "agent_id", "status", "scheduled_at" });

            migrationBuilder.CreateIndex(
                name: "IX_queue_events_causation_event_id",
                table: "queue_events",
                column: "causation_event_id");

            migrationBuilder.CreateIndex(
                name: "IX_queue_events_status_scheduled_at",
                table: "queue_events",
                columns: new[] { "status", "scheduled_at" });

            migrationBuilder.CreateIndex(
                name: "IX_simulation_agents_run_id_site_user_id",
                table: "simulation_agents",
                columns: new[] { "run_id", "site_user_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_simulation_events_agent_id_occurred_at_virtual",
                table: "simulation_events",
                columns: new[] { "agent_id", "occurred_at_virtual" });

            migrationBuilder.CreateIndex(
                name: "IX_simulation_events_run_id_agent_id_session_id",
                table: "simulation_events",
                columns: new[] { "run_id", "agent_id", "session_id" });

            migrationBuilder.CreateIndex(
                name: "IX_simulation_events_run_id_causation_event_id",
                table: "simulation_events",
                columns: new[] { "run_id", "causation_event_id" });

            migrationBuilder.CreateIndex(
                name: "IX_simulation_events_run_id_sequence_no",
                table: "simulation_events",
                columns: new[] { "run_id", "sequence_no" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_simulation_events_session_id_sequence_no",
                table: "simulation_events",
                columns: new[] { "session_id", "sequence_no" });

            migrationBuilder.AddForeignKey(
                name: "FK_agent_memories_simulation_events_source_event_id",
                table: "agent_memories",
                column: "source_event_id",
                principalTable: "simulation_events",
                principalColumn: "event_id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_api_call_logs_simulation_events_event_id",
                table: "api_call_logs",
                column: "event_id",
                principalTable: "simulation_events",
                principalColumn: "event_id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_decision_rounds_decision_sessions_session_id",
                table: "decision_rounds",
                column: "session_id",
                principalTable: "decision_sessions",
                principalColumn: "session_id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_decision_sessions_queue_events_queue_event_id",
                table: "decision_sessions",
                column: "queue_event_id",
                principalTable: "queue_events",
                principalColumn: "queue_event_id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_decision_sessions_simulation_events_run_id_trigger_event_id",
                table: "decision_sessions",
                columns: new[] { "run_id", "trigger_event_id" },
                principalTable: "simulation_events",
                principalColumns: new[] { "run_id", "event_id" },
                onDelete: ReferentialAction.Restrict);
            migrationBuilder.Sql("""
                ALTER TABLE simulation_events ALTER CONSTRAINT "FK_simulation_events_decision_sessions_run_id_agent_id_session~" DEFERRABLE INITIALLY DEFERRED;
                ALTER TABLE simulation_events ADD CHECK (session_id IS NULL OR agent_id IS NOT NULL);
                CREATE FUNCTION reject_event_edit() RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN RAISE EXCEPTION 'simulation_events is append-only'; END; $$;
                CREATE TRIGGER immutable_events BEFORE UPDATE OR DELETE ON simulation_events
                FOR EACH ROW EXECUTE FUNCTION reject_event_edit();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER immutable_events ON simulation_events; DROP FUNCTION reject_event_edit();");
            migrationBuilder.DropForeignKey(
                name: "FK_decision_sessions_simulation_agents_run_id_agent_id",
                table: "decision_sessions");

            migrationBuilder.DropForeignKey(
                name: "FK_queue_events_simulation_agents_agent_id",
                table: "queue_events");

            migrationBuilder.DropForeignKey(
                name: "FK_simulation_events_simulation_agents_run_id_agent_id",
                table: "simulation_events");

            migrationBuilder.DropForeignKey(
                name: "FK_decision_sessions_simulation_events_run_id_trigger_event_id",
                table: "decision_sessions");

            migrationBuilder.DropForeignKey(
                name: "FK_queue_events_simulation_events_causation_event_id",
                table: "queue_events");

            migrationBuilder.DropTable(
                name: "agent_credentials");

            migrationBuilder.DropTable(
                name: "agent_memories");

            migrationBuilder.DropTable(
                name: "agent_states");

            migrationBuilder.DropTable(
                name: "api_call_logs");

            migrationBuilder.DropTable(
                name: "model_calls");

            migrationBuilder.DropTable(
                name: "contact_memories");

            migrationBuilder.DropTable(
                name: "decision_rounds");

            migrationBuilder.DropTable(
                name: "simulation_agents");

            migrationBuilder.DropTable(
                name: "simulation_events");

            migrationBuilder.DropTable(
                name: "decision_sessions");

            migrationBuilder.DropTable(
                name: "queue_events");

            migrationBuilder.DropTable(
                name: "simulation_runs");
        }
    }
}
