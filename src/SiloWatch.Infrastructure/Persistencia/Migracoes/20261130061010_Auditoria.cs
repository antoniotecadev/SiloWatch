using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SiloWatch.Infrastructure.Persistencia.Migracoes
{
    /// <inheritdoc />
    public partial class Auditoria : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "RegistosAuditoria",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DataHora = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UtilizadorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Utilizador = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Perfil = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    Entidade = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    EntidadeId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Alvo = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Accao = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Campo = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    ValorAnterior = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ValorNovo = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    SiloId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RegistosAuditoria", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_RegistosAuditoria_DataHora",
                table: "RegistosAuditoria",
                column: "DataHora");

            migrationBuilder.CreateIndex(
                name: "IX_RegistosAuditoria_SiloId_DataHora",
                table: "RegistosAuditoria",
                columns: new[] { "SiloId", "DataHora" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "RegistosAuditoria");
        }
    }
}
