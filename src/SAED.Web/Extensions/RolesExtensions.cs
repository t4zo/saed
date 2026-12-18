using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using SAED.Core.Extensions;
using SAED.Persistence.Identity;
using SAED.Web.Options;
using System;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using static SAED.Core.Constants.AuthorizationConstants;

namespace SAED.Web.Extensions
{
    public static class RolesExtensions
    {
        // Roda a cada inicialização: cria os papéis que faltam (com as permissões padrão) e dá ao
        // Superuser as permissões novas. As permissões de papéis existentes não são mexidas, porque
        // podem ter sido ajustadas pela tela de Grupos.
        public static async Task<IServiceProvider> CreateRolesAsync(this IServiceProvider serviceProvider)
        {
            var roleManager = serviceProvider.GetRequiredService<RoleManager<ApplicationRole>>();
            var appOptions = serviceProvider.GetRequiredService<IOptionsSnapshot<AppOptions>>().Value;

            foreach (var role in appOptions.Roles)
            {
                if (!await roleManager.RoleExistsAsync(role))
                {
                    await roleManager.CreateAsync(new ApplicationRole { Name = role, NormalizedName = role.ToUpperInvariant() });
                    await SeedRoleClaims(roleManager, role);
                }
            }

            var superuser = await roleManager.FindByNameAsync(Roles.Superuser);
            if (superuser is not null)
            {
                var atuais = (await roleManager.GetClaimsAsync(superuser))
                    .Where(claim => claim.Type == CustomClaimTypes.Permission)
                    .Select(claim => claim.Value)
                    .ToHashSet();
                foreach (var permission in typeof(Permissions).GetAllPublicConstantValues<string>().Where(p => !atuais.Contains(p)))
                {
                    await roleManager.AddClaimAsync(superuser, new Claim(CustomClaimTypes.Permission, permission));
                }
            }

            return serviceProvider;
        }

        private static async Task SeedRoleClaims(RoleManager<ApplicationRole> roleManager, string roleName)
        {
            var permissions = typeof(Permissions).GetAllPublicConstantValues<string>();
            var role = await roleManager.FindByNameAsync(roleName)
                ?? throw new InvalidOperationException($"Grupo {roleName} não encontrado.");

            if (role.Name == Roles.Superuser)
            {
                foreach (var permission in permissions)
                {
                    await roleManager.AddClaimAsync(role, new Claim(CustomClaimTypes.Permission, permission));
                }
            }
            else if (role.Name == Roles.Administrador)
            {
                foreach (var permission in permissions)
                {
                    if (!permission.Contains("Grupos") && !permission.Contains("Usuarios") && !permission.Contains("Auditoria"))
                    {
                        await roleManager.AddClaimAsync(role, new Claim(CustomClaimTypes.Permission, permission));
                    }
                }
            }
            else if (role.Name == Roles.Aplicador)
            {
                await roleManager.AddClaimAsync(role, new Claim(CustomClaimTypes.Permission, Permissions.Avaliacoes.View));
                await roleManager.AddClaimAsync(role, new Claim(CustomClaimTypes.Permission, Permissions.DashboardAplicador.View));
                await roleManager.AddClaimAsync(role, new Claim(CustomClaimTypes.Permission, Permissions.Selecao.View));
                await roleManager.AddClaimAsync(role, new Claim(CustomClaimTypes.Permission, Permissions.Aplicacao.View));
                await roleManager.AddClaimAsync(role, new Claim(CustomClaimTypes.Permission, Permissions.Aplicacao.Create));
                await roleManager.AddClaimAsync(role, new Claim(CustomClaimTypes.Permission, Permissions.CodigosAcesso.Create));
            }
            else if (role.Name == Roles.Diretor)
            {
                // Consulta, sem cadastro: as telas filtram pelas escolas vinculadas ao usuário.
                await roleManager.AddClaimAsync(role, new Claim(CustomClaimTypes.Permission, Permissions.Avaliacoes.View));
                await roleManager.AddClaimAsync(role, new Claim(CustomClaimTypes.Permission, Permissions.Dashboard.View));
                await roleManager.AddClaimAsync(role, new Claim(CustomClaimTypes.Permission, Permissions.Relatorios.View));
                await roleManager.AddClaimAsync(role, new Claim(CustomClaimTypes.Permission, Permissions.Alunos.View));
            }
            else if (role.Name == Roles.Aluno)
            {
                await roleManager.AddClaimAsync(role, new Claim(CustomClaimTypes.Permission, Permissions.DashboardAplicador.View));
                await roleManager.AddClaimAsync(role, new Claim(CustomClaimTypes.Permission, Permissions.Aplicacao.View));
                await roleManager.AddClaimAsync(role, new Claim(CustomClaimTypes.Permission, Permissions.Aplicacao.Create));
                await roleManager.AddClaimAsync(role, new Claim(CustomClaimTypes.Permission, Permissions.Selecao.View));
            }
        }
    }
}