using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SAED.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AlunoNascimentoDateOnly : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Data de nascimento não tem hora nem fuso. Os valores antigos foram gravados em UTC
            // (meia-noite, ou 03:00 se o servidor estivesse em America/Bahia): convertendo em UTC,
            // a data do dia é preservada nos dois casos.
            migrationBuilder.Sql(
                "ALTER TABLE \"Alunos\" ALTER COLUMN \"Nascimento\" TYPE date " +
                "USING (\"Nascimento\" AT TIME ZONE 'UTC')::date;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                "ALTER TABLE \"Alunos\" ALTER COLUMN \"Nascimento\" TYPE timestamp with time zone " +
                "USING (\"Nascimento\"::timestamp AT TIME ZONE 'UTC');");
        }
    }
}
