using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;
using SAED.Core.Constants;
using SAED.Web.Services;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace SAED.Web.Filters
{
    // Telas que dependem do que foi escolhido antes e guardado na sessão (avaliação, aluno, questões).
    // Se a sessão expirou ou a pessoa abriu o link direto, volta para a tela de escolha
    // em vez de estourar NullReferenceException (erro 500). Nas APIs responde 409 com ProblemDetails.
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
    public class RequerSelecaoAttribute : Attribute, IAsyncActionFilter
    {
        public const string SelecaoAvaliacaoUrl = "/avaliacoes";
        public const string SelecaoAlunoUrl = "/aplicador/selecao";

        // Exige também o aluno escolhido na tela de seleção do aplicador.
        public bool Aluno { get; set; }

        // Exige também as questões carregadas no painel do aplicador.
        public bool Questoes { get; set; }

        public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
        {
            var session = context.HttpContext.Session;
            await session.LoadAsync();

            string? faltando = null;
            string? destino = null;

            // Avaliação no endereço: vale ela, não a da sessão. Id inexistente é 404.
            var selecionada = context.HttpContext.RequestServices.GetRequiredService<AvaliacaoSelecionada>();
            if (selecionada.IdDaRota() is not null)
            {
                if (await selecionada.ObterAsync() is null)
                {
                    context.Result = new NotFoundResult();
                    return;
                }
            }
            else if (!Tem(session, SessionConstants.Avaliacao))
            {
                faltando = "avaliação";
                destino = SelecaoAvaliacaoUrl;
            }
            else if (Aluno && !Tem(session, SessionConstants.Aluno))
            {
                faltando = "aluno";
                destino = SelecaoAlunoUrl;
            }
            else if (Questoes && !Tem(session, SessionConstants.Questoes))
            {
                faltando = "questões";
                destino = SelecaoAlunoUrl;
            }

            if (faltando is null)
            {
                await next();
                return;
            }

            var isApi = context.ActionDescriptor.EndpointMetadata.OfType<ApiControllerAttribute>().Any();
            if (isApi)
            {
                context.Result = new ObjectResult(new ProblemDetails
                {
                    Status = StatusCodes.Status409Conflict,
                    Title = "Seleção ausente",
                    Detail = $"Nenhum(a) {faltando} selecionado(a). Selecione novamente e tente outra vez.",
                })
                {
                    StatusCode = StatusCodes.Status409Conflict,
                };
                return;
            }

            context.Result = new RedirectResult(destino!);
        }

        // "null" acontece quando um valor nulo foi serializado (ex.: avaliação inexistente).
        private static bool Tem(ISession session, string key)
        {
            var value = session.GetString(key);
            return !string.IsNullOrEmpty(value) && value != "null";
        }
    }
}
