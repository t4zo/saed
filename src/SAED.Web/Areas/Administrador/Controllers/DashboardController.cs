using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SAED.Core.Constants;
using SAED.Core.Entities;
using SAED.Persistence.Data;
using SAED.Web.Areas.Administrador.ViewModels;
using SAED.Web.Extensions;
using SAED.Web.Filters;
using SAED.Web.Services;
using System.Linq;
using System.Threading.Tasks;

namespace SAED.Web.Areas.Administrador.Controllers
{
    [Area(AuthorizationConstants.Areas.Administrador)]
    [RequerSelecao]
    public class DashboardController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly EscopoEscolas _escopo;

        public DashboardController(ApplicationDbContext context, EscopoEscolas escopo)
        {
            _context = context;
            _escopo = escopo;
        }

        [Authorize(AuthorizationConstants.Permissions.Dashboard.View)]
        public async Task<IActionResult> Index()
        {
            var avaliacao = HttpContext.Session.Obter<Avaliacao>(SessionConstants.Avaliacao);

            // Contagens feitas no banco; antes todas as respostas da avaliação eram carregadas para contar em memória.
            // Usuário vinculado a escolas só vê os números delas.
            var respostas = await _escopo.FiltrarAsync(_context.RespostaAlunos.AsNoTracking().Where(x => x.AvaliacaoId == avaliacao.Id));
            var questoes = respostas.Select(x => x.Alternativa.Questao);

            var qtdAlunos = await respostas.Select(x => x.AlunoId).Distinct().CountAsync();
            var qtdAlunosTotal = await (await _escopo.FiltrarAsync(_context.Alunos.AsNoTracking())).CountAsync();

            var qtdEscolas = await respostas.Select(x => x.Aluno.Turma.Sala.EscolaId).Distinct().CountAsync();
            var qtdEtapas = await respostas.Select(x => x.Aluno.Turma.EtapaId).Distinct().CountAsync();

            var qtdDisciplinas = await questoes.Select(x => x.Descritor.Tema.DisciplinaId).Distinct().CountAsync();
            var qtdTemas = await questoes.Select(x => x.Descritor.TemaId).Distinct().CountAsync();
            var qtdDescritores = await questoes.Select(x => x.DescritorId).Distinct().CountAsync();
            var qtdTotalQuestoes = await questoes.Select(x => x.Id).Distinct().CountAsync();

            var dashboardViewModel = new DashboardViewModel
            {
                QtdAlunos = qtdAlunos,
                QtdAlunosTotal = qtdAlunosTotal,
                QtdEscolas = qtdEscolas,
                QtdEtapas = qtdEtapas,
                QtdDisciplinas = qtdDisciplinas,
                QtdTemas = qtdTemas,
                QtdDescritores = qtdDescritores,
                QtdTotalQuestoes = qtdTotalQuestoes
            };

            return View(dashboardViewModel);
        }
    }
}