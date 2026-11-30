using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace JobExecutorModel.data
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Job",
                columns: table => new
                {
                    JobId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Enqueued = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    JobExecutionDuration = table.Column<TimeSpan>(type: "interval", nullable: false),
                    JobStatus = table.Column<int>(type: "integer", nullable: false),
                    JobExecutor = table.Column<string>(type: "text", nullable: true),
                    JobData = table.Column<string>(type: "text", nullable: true),
                    JobExecutionMessage = table.Column<string>(type: "text", nullable: true),
                    CorrelationId = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                    EmittedBy = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    TriggerId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: true),
                    TriggerExpression = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    NextFireAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    LastOutcomeAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Job", x => x.JobId);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Job_CorrelationId",
                table: "Job",
                column: "CorrelationId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Job");
        }
    }
}
