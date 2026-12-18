using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace SAED.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class LoginDoAlunoPorCodigo : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CodigosAcesso",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:IdentitySequenceOptions", "'1000', '1', '', '', 'False', '1'")
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AvaliacaoId = table.Column<int>(type: "integer", nullable: false),
                    AlunoId = table.Column<int>(type: "integer", nullable: false),
                    CodigoHash = table.Column<string>(type: "text", nullable: false),
                    ValidoAte = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Tentativas = table.Column<int>(type: "integer", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    CreatedDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedBy = table.Column<string>(type: "text", nullable: true),
                    UpdatedDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CodigosAcesso", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CodigosAcesso_Alunos_AlunoId",
                        column: x => x.AlunoId,
                        principalTable: "Alunos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_CodigosAcesso_Avaliacoes_AvaliacaoId",
                        column: x => x.AvaliacaoId,
                        principalTable: "Avaliacoes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CodigosAcesso_AlunoId_AvaliacaoId",
                table: "CodigosAcesso",
                columns: new[] { "AlunoId", "AvaliacaoId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CodigosAcesso_AvaliacaoId",
                table: "CodigosAcesso",
                column: "AvaliacaoId");

            migrationBuilder.CreateIndex(
                name: "IX_CodigosAcesso_ValidoAte",
                table: "CodigosAcesso",
                column: "ValidoAte");

            // O aluno passa a entrar com código de acesso: contas que só têm o papel
            // Aluno perdem a senha, e a troca do carimbo de segurança encerra as sessões abertas.
            migrationBuilder.Sql(@"
UPDATE ""AspNetUsers"" u
SET ""PasswordHash"" = NULL,
    ""SecurityStamp"" = upper(md5(random()::text || u.""Id""))
WHERE EXISTS (
        SELECT 1 FROM ""AspNetUserRoles"" ur
        JOIN ""AspNetRoles"" r ON r.""Id"" = ur.""RoleId""
        WHERE ur.""UserId"" = u.""Id"" AND r.""Name"" = 'Aluno')
  AND NOT EXISTS (
        SELECT 1 FROM ""AspNetUserRoles"" ur
        JOIN ""AspNetRoles"" r ON r.""Id"" = ur.""RoleId""
        WHERE ur.""UserId"" = u.""Id"" AND r.""Name"" <> 'Aluno');");

            // Quem aplica a prova passa a gerar os códigos.
            migrationBuilder.Sql(@"
INSERT INTO ""AspNetRoleClaims"" (""RoleId"", ""ClaimType"", ""ClaimValue"", ""CreatedDate"", ""UpdatedDate"")
SELECT r.""Id"", 'Permission', 'Permissions.CodigosAcesso.Create', now(), now()
FROM ""AspNetRoles"" r
WHERE r.""Name"" IN ('Aplicador', 'Administrador')
  AND NOT EXISTS (
        SELECT 1 FROM ""AspNetRoleClaims"" c
        WHERE c.""RoleId"" = r.""Id"" AND c.""ClaimType"" = 'Permission'
          AND c.""ClaimValue"" = 'Permissions.CodigosAcesso.Create');");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"DELETE FROM ""AspNetRoleClaims"" WHERE ""ClaimType"" = 'Permission' AND ""ClaimValue"" = 'Permissions.CodigosAcesso.Create';");

            migrationBuilder.DropTable(
                name: "CodigosAcesso");
        }
    }
}
