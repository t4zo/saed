using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Controllers;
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
            // Só valores que não vêm crus da requisição (evita injeção de linhas no log):
            // o id já convertido para int pelo model binding e os nomes do descritor da ação.
            var id = context.ActionArguments.TryGetValue("id", out var value) && value is int intId
                ? intId.ToString(System.Globalization.CultureInfo.InvariantCulture)
                : "-";
            var descriptor = context.ActionDescriptor as ControllerActionDescriptor;

            var executed = await next();

            var http = context.HttpContext;
            var logger = http.RequestServices.GetRequiredService<ILoggerFactory>()
                .CreateLogger("SAED.Auditoria.DadosPessoais");

            logger.LogInformation(
                "Dados pessoais: {Usuario} executou {Metodo} {Controller}/{Acao} (id: {Id}) com resultado {Resultado}",
                http.User?.Identity?.Name ?? "anônimo",
                HttpMethods.IsPost(http.Request.Method) ? "POST" : HttpMethods.IsGet(http.Request.Method) ? "GET" : "OUTRO",
                descriptor?.ControllerName ?? "-",
                descriptor?.ActionName ?? "-",
                id,
                executed.Exception is null ? executed.Result?.GetType().Name ?? "-" : "erro");
        }
    }
}
