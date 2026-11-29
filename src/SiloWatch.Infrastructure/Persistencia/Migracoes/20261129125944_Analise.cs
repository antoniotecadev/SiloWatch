using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SiloWatch.Infrastructure.Persistencia.Migracoes
{
    /// <inheritdoc />
    public partial class Analise : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Alertas",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SiloId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SensorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Sensor = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    Regra = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Categoria = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Severidade = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Estado = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Mensagem = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    Temperatura = table.Column<double>(type: "float", nullable: true),
                    VelocidadeGrausDia = table.Column<double>(type: "float", nullable: true),
                    DiasAteCritico = table.Column<double>(type: "float", nullable: true),
                    MediaVizinhos = table.Column<double>(type: "float", nullable: true),
                    CriadoEm = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ActualizadoEm = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ReconhecidoPor = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    ReconhecidoEm = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    TratamentoPor = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    TratamentoEm = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ResolvidoPor = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    ResolvidoEm = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Accao = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    AccaoDescricao = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CondicaoNormalDesde = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    SeveridadeNotificada = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Alertas", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Alertas_Sensores_SensorId",
                        column: x => x.SensorId,
                        principalTable: "Sensores",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Alertas_Silos_SiloId",
                        column: x => x.SiloId,
                        principalTable: "Silos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AnalisesSilo",
                columns: table => new
                {
                    SiloId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CalculadoEm = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    DadosAte = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    SemComunicacao = table.Column<bool>(type: "bit", nullable: false),
                    IndiceRisco = table.Column<int>(type: "int", nullable: false),
                    Estado = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    SensoresValidos = table.Column<int>(type: "int", nullable: false),
                    SensoresAtencao = table.Column<int>(type: "int", nullable: false),
                    SensoresCriticos = table.Column<int>(type: "int", nullable: false),
                    SensoresAvariados = table.Column<int>(type: "int", nullable: false),
                    SensoresSemDados = table.Column<int>(type: "int", nullable: false),
                    DiasAteCritico = table.Column<double>(type: "float", nullable: true),
                    SensoresJson = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AnalisesSilo", x => x.SiloId);
                    table.ForeignKey(
                        name: "FK_AnalisesSilo_Silos_SiloId",
                        column: x => x.SiloId,
                        principalTable: "Silos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Notificacoes",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AlertaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Canal = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Destino = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Assunto = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    Estado = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Erro = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    EnviadaEm = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Notificacoes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Notificacoes_Alertas_AlertaId",
                        column: x => x.AlertaId,
                        principalTable: "Alertas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Alertas_SensorId_Regra",
                table: "Alertas",
                columns: new[] { "SensorId", "Regra" },
                unique: true,
                filter: "[Estado] <> 'Resolvido'");

            migrationBuilder.CreateIndex(
                name: "IX_Alertas_SiloId_Estado",
                table: "Alertas",
                columns: new[] { "SiloId", "Estado" });

            migrationBuilder.CreateIndex(
                name: "IX_Notificacoes_AlertaId",
                table: "Notificacoes",
                column: "AlertaId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AnalisesSilo");

            migrationBuilder.DropTable(
                name: "Notificacoes");

            migrationBuilder.DropTable(
                name: "Alertas");
        }
    }
}
