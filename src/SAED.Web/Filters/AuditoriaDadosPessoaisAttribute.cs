using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System;
using System.Threading.Tasks;

namespace SAED.Web.Filters
{
    // LGPD: registra quem consultou ou alterou dados pessoais (nome, CPF, nascimento de alunos).
    // Os registros saem no log da aplicação com a categoria "SAED.Auditoria.DadosPessoais".
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
    public class AuditoriaDadosPessoaisAttribute : Attribute, IAsyncActionFilter
    {
        public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
        {
            var executed = await next();

            var http = context.HttpContext;
            var logger = http.RequestServices.GetRequiredService<ILoggerFactory>()
                .CreateLogger("SAED.Auditoria.DadosPessoais");

            logger.LogInformation(
                "Dados pessoais: {Usuario} executou {Metodo} {Controller}/{Acao} (id: {Id}) com resultado {Resultado}",
                http.User?.Identity?.Name ?? "anônimo",
                http.Request.Method,
                context.RouteData.Values["controller"],
                context.RouteData.Values["action"],
                context.RouteData.Values["id"] ?? "-",
                executed.Exception is null ? executed.Result?.GetType().Name ?? "-" : "erro");
        }
    }
}
