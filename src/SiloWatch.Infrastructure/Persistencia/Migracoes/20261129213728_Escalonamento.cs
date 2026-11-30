using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SiloWatch.Infrastructure.Persistencia.Migracoes
{
    /// <inheritdoc />
    public partial class Escalonamento : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "CriticoDesde",
                table: "Alertas",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "EscaladoEm",
                table: "Alertas",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NivelEscalonamento",
                table: "Alertas",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Nenhum");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CriticoDesde",
                table: "Alertas");

            migrationBuilder.DropColumn(
                name: "EscaladoEm",
                table: "Alertas");

            migrationBuilder.DropColumn(
                name: "NivelEscalonamento",
                table: "Alertas");
        }
    }
}
