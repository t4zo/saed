using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SAED.Core.Constants;
using SAED.Core.Entities;
using SAED.Persistence.Data;
using SAED.Web.Areas.Aplicador.ViewModels;
using SAED.Web.Extensions;
using SAED.Web.Filters;
using SAED.Web.Mappings;
using SAED.Web.Services;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace SAED.Web.Areas.Aplicador.Controllers
{
    // Cada resposta vai para o banco (RespostasEmAndamento) assim que é confirmada: reiniciar o
    // servidor ou fechar o navegador não perde nada, e escolher o mesmo aluno retoma a prova.
    [Area(AuthorizationConstants.Areas.Aplicador)]
    [Route("[controller]")]
    [RequerSelecao(Aluno = true, Questoes = true)]
    public class AplicacaoController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly AplicacaoDeProvas _aplicacao;

        public AplicacaoController(ApplicationDbContext context, AplicacaoDeProvas aplicacao)
        {
            _context = context;
            _aplicacao = aplicacao;
        }

        [Authorize(AuthorizationConstants.Permissions.Aplicacao.View)]
        [HttpGet("{disciplinaId}/{verificacao}")]
        public async Task<IActionResult> Index(int disciplinaId, string verificacao)
        {
            var questao = Questoes().FirstOrDefault(x => x.Descritor.Tema.DisciplinaId == disciplinaId);
            if (questao is null)
            {
                return RedirectToAction(nameof(Index), "Dashboard");
            }

            return View(nameof(Index), await MontarAsync(questao));
        }

        [Authorize(AuthorizationConstants.Permissions.Aplicacao.View)]
        [HttpGet("{questaoId}")]
        public async Task<IActionResult> Proximo(int questaoId)
        {
            var questao = Questoes().FirstOrDefault(x => x.Id == questaoId);
            if (questao is null)
            {
                return RedirectToAction(nameof(Index), "Dashboard");
            }

            return View(nameof(Index), await MontarAsync(questao));
        }

        [Authorize(AuthorizationConstants.Permissions.Aplicacao.Create)]
        [HttpPost]
        public async Task<IActionResult> Proximo(RespostaViewModel respostaViewModel)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest();
            }

            // Avaliação e aluno vêm da sessão do aplicador, nunca do formulário.
            var avaliacao = HttpContext.Session.Obter<Avaliacao>(SessionConstants.Avaliacao);
            var aluno = HttpContext.Session.Obter<DashboardAplicadorViewModel>(SessionConstants.Aluno).Aluno;
            var questoes = Questoes();

            var questao = questoes.FirstOrDefault(x => x.Id == respostaViewModel.QuestaoId);
            var alternativa = questao?.Alternativas.FirstOrDefault(x => x.Id == respostaViewModel.AlternativaEscolhidaId);
            if (questao is null || alternativa is null)
            {
                return BadRequest();
            }

            await _aplicacao.GravarAsync(avaliacao.Id, aluno.Id, questao.Id, alternativa.Id);

            // Segue para a próxima questão da mesma disciplina; depois da última, volta ao painel.
            var questoesDisciplina = questoes.Where(x => x.Descritor.Tema.DisciplinaId == questao.Descritor.Tema.DisciplinaId).ToList();
            var proxima = questoesDisciplina.SkipWhile(x => x.Id != questao.Id).Skip(1).FirstOrDefault();

            return proxima is null
                ? RedirectToAction(nameof(Index), "Dashboard")
                : RedirectToAction(nameof(Proximo), new { questaoId = proxima.Id });
        }

        private List<Questao> Questoes() => HttpContext.Session.Obter<List<Questao>>(SessionConstants.Questoes);

        private async Task<RespostaViewModel> MontarAsync(Questao questao)
        {
            var avaliacao = HttpContext.Session.Obter<Avaliacao>(SessionConstants.Avaliacao);
            var aluno = HttpContext.Session.Obter<DashboardAplicadorViewModel>(SessionConstants.Aluno).Aluno;

            var respostaViewModel = questao.ToRespostaViewModel();
            respostaViewModel.Populate(avaliacao.Id, aluno.Id, questao);

            // Questão já respondida (retomada ou revisão): a alternativa escolhida vem marcada.
            respostaViewModel.AlternativaEscolhidaId = await _context.RespostasEmAndamento
                .Where(x => x.AvaliacaoId == avaliacao.Id && x.AlunoId == aluno.Id && x.QuestaoId == questao.Id)
                .Select(x => x.AlternativaId)
                .FirstOrDefaultAsync();

            return respostaViewModel;
        }
    }
}
