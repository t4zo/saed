using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SAED.Persistence.Data;
using SAED.Persistence.Identity;
using SAED.Web.Options;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using static SAED.Core.Constants.AuthorizationConstants;

namespace SAED.Web.Extensions
{
    public static class UsersExtensions
    {
        public static async Task<IServiceProvider> CreateUsersAsync(this IServiceProvider serviceProvider)
        {
            var context = serviceProvider.GetRequiredService<ApplicationDbContext>();
            var userManager = serviceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var appOptions = serviceProvider.GetRequiredService<IOptionsSnapshot<AppOptions>>().Value;

            // Os usuários iniciais NÃO ficam mais no appsettings.json (o repositório é público).
            // Em Development vêm do appsettings.Development.json; em produção, se o banco estiver vazio,
            // informe o primeiro administrador por variáveis de ambiente, por exemplo:
            //   AppOptions__Users__0__UserName, AppOptions__Users__0__Email,
            //   AppOptions__Users__0__Password e AppOptions__Users__0__Roles__0=Superuser
            if (appOptions.Users is null || appOptions.Users.Count == 0)
            {
                return serviceProvider;
            }

            if (!await context.Users.AnyAsync())
            {
                var logger = serviceProvider.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(UsersExtensions));

                foreach (var user in appOptions.Users)
                {
                    // Conta só de aluno não tem senha: o aluno entra com o código de acesso.
                    var somenteAluno = user.Roles is { Count: > 0 } && user.Roles.All(role => role == Roles.Aluno);
                    if (string.IsNullOrWhiteSpace(user.UserName) || (!somenteAluno && string.IsNullOrWhiteSpace(user.Password)))
                    {
                        continue;
                    }

                    var applicationUser = new ApplicationUser { Email = user.Email, UserName = user.UserName };
                    var result = somenteAluno
                        ? await userManager.CreateAsync(applicationUser)
                        : await userManager.CreateAsync(applicationUser, user.Password ?? string.Empty);

                    if (!result.Succeeded)
                    {
                        logger.LogError("Não foi possível criar o usuário inicial {UserName}: {Errors}",
                            user.UserName, string.Join("; ", result.Errors.Select(e => e.Description)));
                    }

                    if (result.Succeeded)
                    {
                        foreach (var role in user.Roles ?? new List<string>())
                        {
                            await userManager.AddToRoleAsync(applicationUser, role);
                            await SeedUserClaims(userManager, applicationUser, role);
                        }
                    }

                    await context.SaveChangesAsync();
                }
            }

            return serviceProvider;
        }

        private static async Task SeedUserClaims(UserManager<ApplicationUser> userManager, ApplicationUser user, string roleName)
        {
            if (roleName == Roles.Administrador)
            {
                await userManager.AddClaimsAsync(user, new List<Claim>
                {
                    new(CustomClaimTypes.Permission, Permissions.Dashboard.View),
                    new(CustomClaimTypes.Permission, Permissions.Avaliacoes.View),
                    new(CustomClaimTypes.Permission, Permissions.Avaliacoes.Create),
                    new(CustomClaimTypes.Permission, Permissions.Avaliacoes.Update),
                    new(CustomClaimTypes.Permission, Permissions.Avaliacoes.Delete),
                    new(CustomClaimTypes.Permission, Permissions.Escolas.View),
                    new(CustomClaimTypes.Permission, Permissions.Escolas.Create),
                    new(CustomClaimTypes.Permission, Permissions.Escolas.Update),
                    new(CustomClaimTypes.Permission, Permissions.Escolas.Delete),
                    new(CustomClaimTypes.Permission, Permissions.Disciplinas.View),
                    new(CustomClaimTypes.Permission, Permissions.Disciplinas.Create),
                    new(CustomClaimTypes.Permission, Permissions.Disciplinas.Update),
                    new(CustomClaimTypes.Permission, Permissions.Disciplinas.Delete)
                });
            }
            else if (roleName == Roles.Aplicador)
            {
                await userManager.AddClaimsAsync(user, new List<Claim>
                {
                    new(CustomClaimTypes.Permission, Permissions.Avaliacoes.View),
                    new(CustomClaimTypes.Permission, Permissions.Escolas.View),
                    new(CustomClaimTypes.Permission, Permissions.Disciplinas.View),
                    new(CustomClaimTypes.Permission, Permissions.Selecao.View),
                    new(CustomClaimTypes.Permission, Permissions.Aplicacao.View),
                    new(CustomClaimTypes.Permission, Permissions.Aplicacao.Create)
                });
            }
            else if (roleName == Roles.Aluno)
            {
                await userManager.AddClaimsAsync(user, new List<Claim>
                {
                    new(CustomClaimTypes.Permission, Permissions.DashboardAplicador.View),
                    new(CustomClaimTypes.Permission, Permissions.Aplicacao.View),
                    new(CustomClaimTypes.Permission, Permissions.Aplicacao.Create),
                    new(CustomClaimTypes.Permission, Permissions.Selecao.View)
                });
            }
        }
    }
}