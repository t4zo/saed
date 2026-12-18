using System.Globalization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SAED.Core.Constants;
using SAED.Core.Entities;
using SAED.Persistence.Data;
using SAED.Persistence.Identity;
using SAED.Web.Areas.Aplicador.ViewModels;
using SAED.Web.Extensions;
using System;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using static SAED.Core.Constants.AuthorizationConstants;

namespace SAED.Web.Filters
{
    // A sessão aberta pelo aluno com o código de acesso só serve para a prova dele:
    //
    // - Só abre as telas da aplicação (seleção, painel e questões); o resto, inclusive as APIs
    //   das listas de escolas, turmas e alunos, responde 403.
    // - Fica presa à avaliação do código e ao próprio aluno: escolher outro aluno não passa.
    //
    // Antes, qualquer conta de aluno (CPF como senha) abria a seleção do aplicador e podia
    // responder no lugar de outro aluno ou listar os alunos de qualquer turma.
    public class SessaoDeAlunoFilter : IAsyncActionFilter
    {
        private static readonly string[] PaginasPublicas = { "Privacidade", "Error" };
        private static readonly string[] TelasDaProva = { "Selecao", "Dashboard", "Aplicacao" };

        public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
        {
            var http = context.HttpContext;
            var user = http.User;
            if (user.Identity?.IsAuthenticated != true)
            {
                await next();
                return;
            }

            if (!int.TryParse(user.FindFirstValue(CustomClaimTypes.AlunoDaSessao), out var alunoId)
                || !int.TryParse(user.FindFirstValue(CustomClaimTypes.AvaliacaoDaSessao), out var avaliacaoId))
            {
                // Login de aluno anterior ao código de acesso (CPF como senha): encerra e manda
                // para a entrada do aluno. Quem também é da equipe continua normalmente.
                if (user.IsInRole(Roles.Aluno) && !user.IsInRole(Roles.Aplicador) && !user.IsInRole(Roles.Administrador)
                    && !user.IsInRole(Roles.Superuser) && !user.IsInRole(Roles.Diretor))
                {
                    await http.RequestServices.GetRequiredService<SignInManager<ApplicationUser>>().SignOutAsync();
                    context.Result = new RedirectResult("/aluno");
                    return;
                }

                await next();
                return;
            }

            var area = context.RouteData.Values["area"]?.ToString();
            var controller = context.RouteData.Values["controller"]?.ToString();

            // Páginas públicas (aviso de privacidade, erro) valem para qualquer um.
            if (area is null && PaginasPublicas.Contains(controller, StringComparer.OrdinalIgnoreCase))
            {
                await next();
                return;
            }

            var telaDaProva = string.Equals(area, AuthorizationConstants.Areas.Aplicador, StringComparison.OrdinalIgnoreCase)
                && TelasDaProva.Contains(controller, StringComparer.OrdinalIgnoreCase);
            var listaDeAvaliacoes = area is null && string.Equals(controller, "Avaliacoes", StringComparison.OrdinalIgnoreCase);

            if (!telaDaProva && !listaDeAvaliacoes)
            {
                context.Result = new StatusCodeResult(403);
                return;
            }

            // A avaliação da sessão é sempre a do código.
            var session = http.Session;
            await session.LoadAsync();
            if (session.Get<Avaliacao>(SessionConstants.Avaliacao)?.Id != avaliacaoId)
            {
                var avaliacao = await http.RequestServices.GetRequiredService<ApplicationDbContext>().Avaliacoes
                    .AsNoTracking()
                    .FirstOrDefaultAsync(x => x.Id == avaliacaoId);
                if (avaliacao is null)
                {
                    context.Result = new StatusCodeResult(403);
                    return;
                }
                session.Set(SessionConstants.Avaliacao, avaliacao);
            }

            var propria = $"/aplicador/selecao/{alunoId}";
            if (listaDeAvaliacoes)
            {
                context.Result = new RedirectResult(propria);
                return;
            }

            if (string.Equals(controller, "Selecao", StringComparison.OrdinalIgnoreCase))
            {
                if (HttpMethods.IsGet(http.Request.Method) && context.RouteData.Values["alunoId"]?.ToString() != alunoId.ToString(CultureInfo.InvariantCulture))
                {
                    context.Result = new RedirectResult(propria);
                    return;
                }

                if (HttpMethods.IsPost(http.Request.Method)
                    && context.ActionArguments.Values.OfType<DashboardAplicadorViewModel>().FirstOrDefault()?.AlunoId != alunoId)
                {
                    context.Result = new StatusCodeResult(403);
                    return;
                }
            }

            await next();
        }
    }
}
