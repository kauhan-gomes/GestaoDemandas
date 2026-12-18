using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GestaoDemandas.Infrastructure.Persistencia.Migracoes
{
    /// <inheritdoc />
    public partial class GestaoTempoEFoco : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "tempo_estimado_minutos",
                table: "tickets",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "tempo_estimado_minutos",
                table: "modelos_recorrentes",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ticket_pausas",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    inicio_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    fim_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    observacao = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    ticket_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_ticket_pausas", x => x.id);
                    table.ForeignKey(
                        name: "fk_ticket_pausas_tickets_ticket_id",
                        column: x => x.ticket_id,
                        principalTable: "tickets",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_ticket_pausas_ticket_id",
                table: "ticket_pausas",
                column: "ticket_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ticket_pausas");

            migrationBuilder.DropColumn(
                name: "tempo_estimado_minutos",
                table: "tickets");

            migrationBuilder.DropColumn(
                name: "tempo_estimado_minutos",
                table: "modelos_recorrentes");
        }
    }
}
