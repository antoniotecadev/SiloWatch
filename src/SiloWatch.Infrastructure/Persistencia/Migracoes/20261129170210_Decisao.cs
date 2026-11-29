using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SiloWatch.Infrastructure.Persistencia.Migracoes
{
    /// <inheritdoc />
    public partial class Decisao : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "PrecoMedioToneladaKz",
                table: "AnalisesSilo",
                type: "decimal(14,0)",
                precision: 14,
                scale: 0,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "Problema",
                table: "AnalisesSilo",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "StockToneladas",
                table: "AnalisesSilo",
                type: "decimal(12,2)",
                precision: 12,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "ToneladasRisco",
                table: "AnalisesSilo",
                type: "decimal(12,1)",
                precision: 12,
                scale: 1,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "ValorRiscoKz",
                table: "AnalisesSilo",
                type: "decimal(18,0)",
                precision: 18,
                scale: 0,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.CreateTable(
                name: "DecisoesArejamento",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SiloId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Inicio = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Fim = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    EnergiaKWh = table.Column<double>(type: "float", nullable: false),
                    Estado = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    RegistadaPor = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    RegistadaEm = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ExecutadaPor = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    ExecutadaEm = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Nota = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DecisoesArejamento", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DecisoesArejamento_Silos_SiloId",
                        column: x => x.SiloId,
                        principalTable: "Silos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "LeiturasExteriores",
                columns: table => new
                {
                    UnidadeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DataHora = table.Column<DateTimeOffset>(type: "datetimeoffset(0)", precision: 0, nullable: false),
                    Temperatura = table.Column<double>(type: "float", nullable: false),
                    HumidadeRelativa = table.Column<double>(type: "float", nullable: false),
                    PrecipitacaoMm = table.Column<double>(type: "float", nullable: false),
                    ProbabilidadeChuva = table.Column<int>(type: "int", nullable: true),
                    EPrevisao = table.Column<bool>(type: "bit", nullable: false),
                    Fonte = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ObtidaEm = table.Column<DateTimeOffset>(type: "datetimeoffset(0)", precision: 0, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LeiturasExteriores", x => new { x.UnidadeId, x.DataHora });
                    table.ForeignKey(
                        name: "FK_LeiturasExteriores_Unidades_UnidadeId",
                        column: x => x.UnidadeId,
                        principalTable: "Unidades",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Lotes",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SiloId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DataEntrada = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ToneladasEntrada = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    ToneladasActuais = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    HumidadeEntrada = table.Column<double>(type: "float", nullable: false),
                    Impurezas = table.Column<double>(type: "float", nullable: false),
                    Origem = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    PrecoToneladaKz = table.Column<decimal>(type: "decimal(14,2)", precision: 14, scale: 2, nullable: false),
                    Estado = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Lotes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Lotes_Silos_SiloId",
                        column: x => x.SiloId,
                        principalTable: "Silos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "MovimentosLote",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LoteId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DataHora = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Toneladas = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    Destino = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MovimentosLote", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MovimentosLote_Lotes_LoteId",
                        column: x => x.LoteId,
                        principalTable: "Lotes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DecisoesArejamento_SiloId_RegistadaEm",
                table: "DecisoesArejamento",
                columns: new[] { "SiloId", "RegistadaEm" });

            migrationBuilder.CreateIndex(
                name: "IX_Lotes_SiloId_Estado",
                table: "Lotes",
                columns: new[] { "SiloId", "Estado" });

            migrationBuilder.CreateIndex(
                name: "IX_MovimentosLote_LoteId",
                table: "MovimentosLote",
                column: "LoteId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DecisoesArejamento");

            migrationBuilder.DropTable(
                name: "LeiturasExteriores");

            migrationBuilder.DropTable(
                name: "MovimentosLote");

            migrationBuilder.DropTable(
                name: "Lotes");

            migrationBuilder.DropColumn(
                name: "PrecoMedioToneladaKz",
                table: "AnalisesSilo");

            migrationBuilder.DropColumn(
                name: "Problema",
                table: "AnalisesSilo");

            migrationBuilder.DropColumn(
                name: "StockToneladas",
                table: "AnalisesSilo");

            migrationBuilder.DropColumn(
                name: "ToneladasRisco",
                table: "AnalisesSilo");

            migrationBuilder.DropColumn(
                name: "ValorRiscoKz",
                table: "AnalisesSilo");
        }
    }
}
