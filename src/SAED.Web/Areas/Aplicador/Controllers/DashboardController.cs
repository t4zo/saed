using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SAED.Core.Constants;
using SAED.Core.Entities;
using SAED.Persistence.Data;
using SAED.Persistence.Identity;
using SAED.Web.Areas.Aplicador.ViewModels;
using SAED.Web.Extensions;
using SAED.Web.Filters;
using SAED.Web.Services;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace SAED.Web.Areas.Aplicador.Controllers
{
    [Area(AuthorizationConstants.Areas.Aplicador)]
    [RequerSelecao(Aluno = true)]
    public class DashboardController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly AplicacaoDeProvas _aplicacao;
        private readonly SignInManager<ApplicationUser> _signInManager;

        public DashboardController(ApplicationDbContext context, AplicacaoDeProvas aplicacao, SignInManager<ApplicationUser> signInManager)
        {
            _context = context;
            _aplicacao = aplicacao;
            _signInManager = signInManager;
        }

        [Authorize(AuthorizationConstants.Permissions.DashboardAplicador.View)]
        public async Task<IActionResult> Index()
        {
            var avaliacao = HttpContext.Session.Obter<Avaliacao>(SessionConstants.Avaliacao);
            var dashboardAplicadorViewModel = HttpContext.Session.Obter<DashboardAplicadorViewModel>(SessionConstants.Aluno);

            if (await _aplicacao.FinalizadaAsync(avaliacao.Id, dashboardAplicadorViewModel.AlunoId))
            {
                if (User.HasClaim(x => x.Type == AuthorizationConstants.CustomClaimTypes.AlunoDaSessao))
                {
                    return await DepoisDeConcluirAsync(null);
                }

                TempData["Mensagem"] = $"{dashboardAplicadorViewModel.Aluno.Nome} já concluiu esta avaliação.";
                return Redirect("/aplicador/selecao");
            }

            var questoes = await _aplicacao.QuestoesAsync(avaliacao.Id, dashboardAplicadorViewModel.EtapaId);
            HttpContext.Session.Set(SessionConstants.Questoes, questoes);

            dashboardAplicadorViewModel.Questoes = questoes;
            dashboardAplicadorViewModel.RespostasViewModel = await RespostasAsync(avaliacao.Id, dashboardAplicadorViewModel.AlunoId, questoes);

            return View(dashboardAplicadorViewModel);
        }

        // Conclui a prova: as respostas em andamento viram definitivas numa única transação.
        [Authorize(AuthorizationConstants.Permissions.DashboardAplicador.View)]
        [HttpPost]
        public async Task<IActionResult> Index(string _)
        {
            var avaliacao = HttpContext.Session.Obter<Avaliacao>(SessionConstants.Avaliacao);
            var dashboardAplicadorViewModel = HttpContext.Session.Obter<DashboardAplicadorViewModel>(SessionConstants.Aluno);
            var alunoId = dashboardAplicadorViewModel.AlunoId;

            var resultado = await _aplicacao.ConcluirAsync(avaliacao.Id, alunoId);

            // Enviar duas vezes (duplo clique, voltar e reenviar) não duplica nem apaga nada.
            if (resultado.Situacao == AplicacaoDeProvas.Conclusao.JaConcluida)
            {
                return await DepoisDeConcluirAsync(null);
            }

            if (resultado.Situacao == AplicacaoDeProvas.Conclusao.SemRespostas)
            {
                TempData["Mensagem"] = "Nenhuma questão foi respondida. Responda ao menos uma antes de concluir.";
                return RedirectToAction(nameof(Index));
            }

            var totalQuestoes = HttpContext.Session.Get<List<Questao>>(SessionConstants.Questoes)?.Count ?? resultado.Respondidas;
            HttpContext.Session.Remove(SessionConstants.Aluno);
            HttpContext.Session.Remove(SessionConstants.Questoes);

            var nome = await _context.Alunos.Where(x => x.Id == alunoId).Select(x => x.Nome).SingleAsync();
            return await DepoisDeConcluirAsync($"Prova de {nome} concluída: {resultado.Respondidas} de {totalQuestoes} questões respondidas.");
        }

        // O aplicador volta à escolha da avaliação; o aluno que entrou com código sai do sistema.
        private async Task<IActionResult> DepoisDeConcluirAsync(string? mensagem)
        {
            if (User.HasClaim(x => x.Type == AuthorizationConstants.CustomClaimTypes.AlunoDaSessao))
            {
                await _signInManager.SignOutAsync();
                HttpContext.Session.Clear();
                TempData["Mensagem"] = (mensagem ?? "Esta prova já foi concluída.") + " Pode entregar o dispositivo ao aplicador.";
                return Redirect("/aluno");
            }

            if (mensagem is not null)
            {
                TempData["Mensagem"] = mensagem;
            }
            return Redirect("/avaliacoes");
        }

        private async Task<RespostasViewModel> RespostasAsync(int avaliacaoId, int alunoId, List<Questao> questoes)
        {
            var escolhidas = await _context.RespostasEmAndamento
                .AsNoTracking()
                .Where(x => x.AvaliacaoId == avaliacaoId && x.AlunoId == alunoId)
                .ToDictionaryAsync(x => x.QuestaoId, x => x.AlternativaId);

            return new RespostasViewModel
            {
                AvaliacaoId = avaliacaoId,
                AlunoId = alunoId,
                Respostas = questoes
                    .Where(questao => escolhidas.ContainsKey(questao.Id))
                    .Select(questao => new RespostaViewModel
                    {
                        AvaliacaoId = avaliacaoId,
                        AlunoId = alunoId,
                        QuestaoId = questao.Id,
                        AlternativaEscolhidaId = escolhidas[questao.Id],
                        AlternativaEscolhida = questao.Alternativas.FirstOrDefault(a => a.Id == escolhidas[questao.Id]),
                    })
                    .ToList(),
            };
        }
    }
}
