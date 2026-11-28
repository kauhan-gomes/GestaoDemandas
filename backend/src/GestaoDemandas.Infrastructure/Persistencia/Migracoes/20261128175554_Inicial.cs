using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GestaoDemandas.Infrastructure.Persistencia.Migracoes
{
    /// <inheritdoc />
    public partial class Inicial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateSequence(
                name: "ticket_numero_seq");

            migrationBuilder.CreateTable(
                name: "filiais",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    nome = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    fuso_horario = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    ativa = table.Column<bool>(type: "boolean", nullable: false),
                    criada_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    datas_sem_expediente = table.Column<string>(type: "jsonb", nullable: true),
                    expedientes = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_filiais", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "modelos_recorrentes",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    titulo = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    descricao = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    prioridade = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    data_inicio = table.Column<DateOnly>(type: "date", nullable: false),
                    data_fim = table.Column<DateOnly>(type: "date", nullable: true),
                    filial_id = table.Column<Guid>(type: "uuid", nullable: false),
                    responsavel_id = table.Column<Guid>(type: "uuid", nullable: false),
                    ativo = table.Column<bool>(type: "boolean", nullable: false),
                    criado_por_id = table.Column<Guid>(type: "uuid", nullable: false),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    dia_mes = table.Column<int>(type: "integer", nullable: true),
                    dia_semana = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    frequencia = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    somente_dias_uteis = table.Column<bool>(type: "boolean", nullable: false),
                    prazo_dias = table.Column<int>(type: "integer", nullable: true),
                    prazo_em_dias_uteis = table.Column<bool>(type: "boolean", nullable: false),
                    prazo_hora = table.Column<TimeOnly>(type: "time without time zone", nullable: true),
                    tipo_prazo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_modelos_recorrentes", x => x.id);
                    table.ForeignKey(
                        name: "fk_modelos_recorrentes_filiais_filial_id",
                        column: x => x.filial_id,
                        principalTable: "filiais",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "tickets",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    numero = table.Column<long>(type: "bigint", nullable: false, defaultValueSql: "nextval('ticket_numero_seq')"),
                    titulo = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    descricao = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    prioridade = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    periodicidade = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    prazo = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    filial_id = table.Column<Guid>(type: "uuid", nullable: false),
                    responsavel_id = table.Column<Guid>(type: "uuid", nullable: false),
                    iniciado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    finalizado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    modelo_recorrente_id = table.Column<Guid>(type: "uuid", nullable: true),
                    chave_periodo = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    criado_por_id = table.Column<Guid>(type: "uuid", nullable: true),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_tickets", x => x.id);
                    table.ForeignKey(
                        name: "fk_tickets_filiais_filial_id",
                        column: x => x.filial_id,
                        principalTable: "filiais",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_tickets_modelos_recorrentes_modelo_recorrente_id",
                        column: x => x.modelo_recorrente_id,
                        principalTable: "modelos_recorrentes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ticket_eventos",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tipo = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    autor_id = table.Column<Guid>(type: "uuid", nullable: true),
                    em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    motivo = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    antes = table.Column<string>(type: "jsonb", nullable: false),
                    depois = table.Column<string>(type: "jsonb", nullable: false),
                    ticket_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_ticket_eventos", x => x.id);
                    table.ForeignKey(
                        name: "fk_ticket_eventos_tickets_ticket_id",
                        column: x => x.ticket_id,
                        principalTable: "tickets",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ticket_impedimentos",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    motivo = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    inicio_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    fim_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ticket_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_ticket_impedimentos", x => x.id);
                    table.ForeignKey(
                        name: "fk_ticket_impedimentos_tickets_ticket_id",
                        column: x => x.ticket_id,
                        principalTable: "tickets",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_filiais_nome",
                table: "filiais",
                column: "nome",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_modelos_recorrentes_ativo_filial_id",
                table: "modelos_recorrentes",
                columns: new[] { "ativo", "filial_id" });

            migrationBuilder.CreateIndex(
                name: "ix_modelos_recorrentes_filial_id",
                table: "modelos_recorrentes",
                column: "filial_id");

            migrationBuilder.CreateIndex(
                name: "ix_modelos_recorrentes_responsavel_id",
                table: "modelos_recorrentes",
                column: "responsavel_id");

            migrationBuilder.CreateIndex(
                name: "ix_ticket_eventos_ticket_id_em",
                table: "ticket_eventos",
                columns: new[] { "ticket_id", "em" });

            migrationBuilder.CreateIndex(
                name: "ix_ticket_impedimentos_ticket_id",
                table: "ticket_impedimentos",
                column: "ticket_id");

            migrationBuilder.CreateIndex(
                name: "ix_tickets_filial_id_status",
                table: "tickets",
                columns: new[] { "filial_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ix_tickets_modelo_recorrente_id_chave_periodo",
                table: "tickets",
                columns: new[] { "modelo_recorrente_id", "chave_periodo" },
                unique: true,
                filter: "modelo_recorrente_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_tickets_numero",
                table: "tickets",
                column: "numero",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_tickets_prazo",
                table: "tickets",
                column: "prazo");

            migrationBuilder.CreateIndex(
                name: "ix_tickets_responsavel_id_status",
                table: "tickets",
                columns: new[] { "responsavel_id", "status" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ticket_eventos");

            migrationBuilder.DropTable(
                name: "ticket_impedimentos");

            migrationBuilder.DropTable(
                name: "tickets");

            migrationBuilder.DropTable(
                name: "modelos_recorrentes");

            migrationBuilder.DropTable(
                name: "filiais");

            migrationBuilder.DropSequence(
                name: "ticket_numero_seq");
        }
    }
}
