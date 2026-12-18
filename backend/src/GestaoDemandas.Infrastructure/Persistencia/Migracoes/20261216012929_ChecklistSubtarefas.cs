using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GestaoDemandas.Infrastructure.Persistencia.Migracoes
{
    /// <inheritdoc />
    public partial class ChecklistSubtarefas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "checklist",
                table: "modelos_recorrentes",
                type: "jsonb",
                nullable: false,
                defaultValueSql: "'[]'::jsonb");

            migrationBuilder.CreateTable(
                name: "ticket_checklist_itens",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    ordem = table.Column<int>(type: "integer", nullable: false),
                    titulo = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    concluido = table.Column<bool>(type: "boolean", nullable: false),
                    concluido_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    concluido_por_id = table.Column<Guid>(type: "uuid", nullable: true),
                    ticket_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_ticket_checklist_itens", x => x.id);
                    table.ForeignKey(
                        name: "fk_ticket_checklist_itens_asp_net_users_concluido_por_id",
                        column: x => x.concluido_por_id,
                        principalTable: "usuarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_ticket_checklist_itens_tickets_ticket_id",
                        column: x => x.ticket_id,
                        principalTable: "tickets",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_ticket_checklist_itens_concluido_por_id",
                table: "ticket_checklist_itens",
                column: "concluido_por_id");

            migrationBuilder.CreateIndex(
                name: "ix_ticket_checklist_itens_ticket_id_ordem",
                table: "ticket_checklist_itens",
                columns: new[] { "ticket_id", "ordem" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ticket_checklist_itens");

            migrationBuilder.DropColumn(
                name: "checklist",
                table: "modelos_recorrentes");
        }
    }
}
