using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SAED.Persistence.Migrations
{
    // As telas de Grupos e Usuários gravavam as permissões com o tipo "Permissions", mas a
    // autorização só aceita "Permission": o que era marcado nessas telas não liberava nada.
    public partial class CorrigeTipoDasPermissoes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"UPDATE ""AspNetRoleClaims"" SET ""ClaimType"" = 'Permission' WHERE ""ClaimType"" = 'Permissions';");
            migrationBuilder.Sql(@"UPDATE ""AspNetUserClaims"" SET ""ClaimType"" = 'Permission' WHERE ""ClaimType"" = 'Permissions';");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Sem volta: não dá para saber quais eram "Permissions" antes.
        }
    }
}
