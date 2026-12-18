using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SAED.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RespostasEmAndamento : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "RespostasEmAndamento",
                columns: table => new
                {
                    AvaliacaoId = table.Column<int>(type: "integer", nullable: false),
                    AlunoId = table.Column<int>(type: "integer", nullable: false),
                    QuestaoId = table.Column<int>(type: "integer", nullable: false),
                    AlternativaId = table.Column<int>(type: "integer", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    CreatedDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedBy = table.Column<string>(type: "text", nullable: true),
                    UpdatedDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RespostasEmAndamento", x => new { x.AvaliacaoId, x.AlunoId, x.QuestaoId });
                    table.ForeignKey(
                        name: "FK_RespostasEmAndamento_Alternativas_AlternativaId",
                        column: x => x.AlternativaId,
                        principalTable: "Alternativas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_RespostasEmAndamento_Alunos_AlunoId",
                        column: x => x.AlunoId,
                        principalTable: "Alunos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_RespostasEmAndamento_Avaliacoes_AvaliacaoId",
                        column: x => x.AvaliacaoId,
                        principalTable: "Avaliacoes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_RespostasEmAndamento_Questoes_QuestaoId",
                        column: x => x.QuestaoId,
                        principalTable: "Questoes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_RespostasEmAndamento_AlternativaId",
                table: "RespostasEmAndamento",
                column: "AlternativaId");

            migrationBuilder.CreateIndex(
                name: "IX_RespostasEmAndamento_AlunoId",
                table: "RespostasEmAndamento",
                column: "AlunoId");

            migrationBuilder.CreateIndex(
                name: "IX_RespostasEmAndamento_QuestaoId",
                table: "RespostasEmAndamento",
                column: "QuestaoId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "RespostasEmAndamento");
        }
    }
}
