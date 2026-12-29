using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BidHub.Catalog.Infrastructure.Migrations
{
    public partial class LotNumbers : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateSequence<int>(
                name: "lot_numbers",
                schema: "catalog");

            migrationBuilder.AddColumn<int>(
                name: "lot_number",
                schema: "catalog",
                table: "moderation_decisions",
                type: "integer",
                nullable: true);

            migrationBuilder.Sql(
                """
                UPDATE catalog.moderation_decisions AS decision
                SET lot_number = numbered.lot_number, applied_at = NULL
                FROM (
                    SELECT approved.id, nextval('catalog.lot_numbers')::int AS lot_number
                    FROM (
                        SELECT id
                        FROM catalog.moderation_decisions
                        WHERE outcome = 'Approved'
                        ORDER BY decided_at, id
                    ) AS approved
                ) AS numbered
                WHERE numbered.id = decision.id;

                UPDATE catalog.outbox AS message
                SET payload = jsonb_set(message.payload, '{lotNumber}', to_jsonb(decision.lot_number))
                FROM catalog.moderation_decisions AS decision
                WHERE decision.id = message.id AND message.type = 'LotApproved';
                """);

            migrationBuilder.AlterColumn<int>(
                name: "lot_number",
                schema: "catalog",
                table: "moderation_decisions",
                type: "integer",
                nullable: true,
                defaultValueSql: "nextval('catalog.lot_numbers')",
                oldClrType: typeof(int),
                oldType: "integer",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "ux_moderation_decisions_lot_number",
                schema: "catalog",
                table: "moderation_decisions",
                column: "lot_number",
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_moderation_decisions_lot_number",
                schema: "catalog",
                table: "moderation_decisions",
                sql: "outcome <> 'Approved' OR lot_number IS NOT NULL");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ux_moderation_decisions_lot_number",
                schema: "catalog",
                table: "moderation_decisions");

            migrationBuilder.DropCheckConstraint(
                name: "ck_moderation_decisions_lot_number",
                schema: "catalog",
                table: "moderation_decisions");

            migrationBuilder.DropColumn(
                name: "lot_number",
                schema: "catalog",
                table: "moderation_decisions");

            migrationBuilder.DropSequence(
                name: "lot_numbers",
                schema: "catalog");
        }
    }
}
