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
        private readonly CodigosDeAcesso _codigos;
        private readonly SignInManager<ApplicationUser> _signInManager;

        public DashboardController(ApplicationDbContext context, CodigosDeAcesso codigos, SignInManager<ApplicationUser> signInManager)
        {
            _context = context;
            _codigos = codigos;
            _signInManager = signInManager;
        }

        [Authorize(AuthorizationConstants.Permissions.DashboardAplicador.View)]
        public async Task<IActionResult> Index()
        {
            var avaliacao = HttpContext.Session.Get<Avaliacao>(SessionConstants.Avaliacao);
            var dashboardAplicadorViewModel = HttpContext.Session.Get<DashboardAplicadorViewModel>(SessionConstants.Aluno);

            if (await FinalizadaAsync(avaliacao.Id, dashboardAplicadorViewModel.AlunoId))
            {
                if (User.HasClaim(x => x.Type == AuthorizationConstants.CustomClaimTypes.AlunoDaSessao))
                {
                    return await DepoisDeConcluirAsync(null);
                }

                TempData["Mensagem"] = $"{dashboardAplicadorViewModel.Aluno.Nome} já concluiu esta avaliação.";
                return Redirect("/aplicador/selecao");
            }

            var questoes = await CarregarQuestoesAsync(avaliacao.Id, dashboardAplicadorViewModel.EtapaId);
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
            var avaliacao = HttpContext.Session.Get<Avaliacao>(SessionConstants.Avaliacao);
            var dashboardAplicadorViewModel = HttpContext.Session.Get<DashboardAplicadorViewModel>(SessionConstants.Aluno);
            var alunoId = dashboardAplicadorViewModel.AlunoId;

            await using var transacao = await _context.Database.BeginTransactionAsync();

            // Trava a linha do aluno até o fim da transação: dois envios simultâneos não passam juntos
            // pela verificação abaixo.
            await _context.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM \"Alunos\" WHERE \"Id\" = {alunoId} FOR UPDATE");

            // Enviar duas vezes (duplo clique, voltar e reenviar) não duplica nem apaga nada.
            if (await FinalizadaAsync(avaliacao.Id, alunoId))
            {
                return await DepoisDeConcluirAsync(null);
            }

            var emAndamento = await _context.RespostasEmAndamento
                .Where(x => x.AvaliacaoId == avaliacao.Id && x.AlunoId == alunoId)
                .ToListAsync();

            if (emAndamento.Count == 0)
            {
                TempData["Mensagem"] = "Nenhuma questão foi respondida. Responda ao menos uma antes de concluir.";
                return RedirectToAction(nameof(Index));
            }

            _context.RespostaAlunos.AddRange(emAndamento.Select(x => new RespostaAluno
            {
                AvaliacaoId = x.AvaliacaoId,
                AlunoId = x.AlunoId,
                AlternativaId = x.AlternativaId,
            }));
            _context.RespostasEmAndamento.RemoveRange(emAndamento);

            await _context.SaveChangesAsync();
            await transacao.CommitAsync();

            var totalQuestoes = HttpContext.Session.Get<List<Questao>>(SessionConstants.Questoes)?.Count ?? emAndamento.Count;
            HttpContext.Session.Remove(SessionConstants.Aluno);
            HttpContext.Session.Remove(SessionConstants.Questoes);

            // O código de acesso do aluno para esta avaliação não serve mais.
            await _codigos.RemoverAsync(avaliacao.Id, alunoId);

            var nome = await _context.Alunos.Where(x => x.Id == alunoId).Select(x => x.Nome).SingleAsync();
            return await DepoisDeConcluirAsync($"Prova de {nome} concluída: {emAndamento.Count} de {totalQuestoes} questões respondidas.");
        }

        // O aplicador volta à escolha da avaliação; o aluno que entrou com código sai do sistema.
        private async Task<IActionResult> DepoisDeConcluirAsync(string mensagem)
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

        private Task<bool> FinalizadaAsync(int avaliacaoId, int alunoId) =>
            _context.RespostaAlunos.AnyAsync(x => x.AvaliacaoId == avaliacaoId && x.AlunoId == alunoId);

        private async Task<List<Questao>> CarregarQuestoesAsync(int avaliacaoId, int etapaId)
        {
            // Ordem fixa (questões e alternativas por Id): a letra de cada alternativa não muda
            // quando a prova é retomada em outra sessão.
            var questoes = await _context.Questoes
                .AsNoTracking()
                .Include(x => x.Descritor)
                .ThenInclude(x => x.Tema)
                .ThenInclude(x => x.Disciplina)
                .Include(x => x.Alternativas.OrderBy(a => a.Id))
                .Where(x => x.Avaliacoes.Any(y => y.Id == avaliacaoId))
                .Where(x => x.EtapaId == etapaId)
                .OrderBy(x => x.Id)
                .ToListAsync();

            foreach (var questao in questoes)
            {
                questao.ClearReferenceCycle();

                foreach (var alternativa in questao.Alternativas)
                {
                    alternativa.ClearReferenceCycle();
                }
            }

            return questoes;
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
