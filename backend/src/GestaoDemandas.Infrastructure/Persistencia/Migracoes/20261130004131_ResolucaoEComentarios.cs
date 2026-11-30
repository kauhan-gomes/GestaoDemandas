using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GestaoDemandas.Infrastructure.Persistencia.Migracoes
{
    /// <inheritdoc />
    public partial class ResolucaoEComentarios : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "resolucao",
                table: "tickets",
                type: "character varying(4000)",
                maxLength: 4000,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ticket_comentarios",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    autor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    texto = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ticket_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_ticket_comentarios", x => x.id);
                    table.ForeignKey(
                        name: "fk_ticket_comentarios_asp_net_users_autor_id",
                        column: x => x.autor_id,
                        principalTable: "usuarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_ticket_comentarios_tickets_ticket_id",
                        column: x => x.ticket_id,
                        principalTable: "tickets",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_ticket_comentarios_autor_id",
                table: "ticket_comentarios",
                column: "autor_id");

            migrationBuilder.CreateIndex(
                name: "ix_ticket_comentarios_ticket_id_em",
                table: "ticket_comentarios",
                columns: new[] { "ticket_id", "em" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ticket_comentarios");

            migrationBuilder.DropColumn(
                name: "resolucao",
                table: "tickets");
        }
    }
}
