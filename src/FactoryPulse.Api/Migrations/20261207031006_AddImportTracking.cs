using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FactoryPulse.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddImportTracking : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ImportBatchId",
                table: "Measurements",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ImportBatches",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    DatasetName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    SourceReference = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    License = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    MappingVersion = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    FileName = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    Sha256 = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    ImportedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    RowsProcessed = table.Column<int>(type: "integer", nullable: false),
                    AcceptedRows = table.Column<int>(type: "integer", nullable: false),
                    RejectedRows = table.Column<int>(type: "integer", nullable: false),
                    WarningRows = table.Column<int>(type: "integer", nullable: false),
                    InsertedMeasurements = table.Column<int>(type: "integer", nullable: false),
                    DuplicateMeasurements = table.Column<int>(type: "integer", nullable: false),
                    ConflictingMeasurements = table.Column<int>(type: "integer", nullable: false),
                    MissingMeasurements = table.Column<int>(type: "integer", nullable: false),
                    RejectedMeasurements = table.Column<int>(type: "integer", nullable: false),
                    DiagnosticCount = table.Column<int>(type: "integer", nullable: false),
                    DiagnosticsJson = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ImportBatches", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Measurements_ImportBatchId",
                table: "Measurements",
                column: "ImportBatchId");

            migrationBuilder.AddForeignKey(
                name: "FK_Measurements_ImportBatches_ImportBatchId",
                table: "Measurements",
                column: "ImportBatchId",
                principalTable: "ImportBatches",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Measurements_ImportBatches_ImportBatchId",
                table: "Measurements");

            migrationBuilder.DropTable(
                name: "ImportBatches");

            migrationBuilder.DropIndex(
                name: "IX_Measurements_ImportBatchId",
                table: "Measurements");

            migrationBuilder.DropColumn(
                name: "ImportBatchId",
                table: "Measurements");
        }
    }
}
