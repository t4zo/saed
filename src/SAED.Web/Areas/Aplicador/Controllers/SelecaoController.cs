using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using SAED.Core.Constants;
using SAED.Core.Entities;
using SAED.Persistence.Data;
using SAED.Web.Areas.Aplicador.ViewModels;
using SAED.Web.Extensions;
using SAED.Web.Filters;
using SAED.Web.Services;
using System.Linq;
using System.Threading.Tasks;

namespace SAED.Web.Areas.Aplicador.Controllers
{
    [Area(AuthorizationConstants.Areas.Aplicador)]
    [RequerSelecao]
    public class SelecaoController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly EscopoEscolas _escopo;

        public SelecaoController(ApplicationDbContext context, EscopoEscolas escopo)
        {
            _context = context;
            _escopo = escopo;
        }

        [Authorize(AuthorizationConstants.Permissions.Selecao.View)]
        public async Task<IActionResult> Index()
        {
            var avaliacao = HttpContext.Session.Obter<Avaliacao>(SessionConstants.Avaliacao);

            var allEtapas = await _context.AvaliacaoDisciplinasEtapas
                .AsNoTracking()
                .Include(x => x.Etapa)
                .ThenInclude(x => x.Turmas)
                .ThenInclude(x => x.Sala)
                .Where(x => x.AvaliacaoId == avaliacao.Id)
                .Select(x => x.Etapa)
                .ToListAsync();

            var etapas = allEtapas.Distinct().ToList();

            HttpContext.Session.Clear();
            HttpContext.Session.Set(SessionConstants.Avaliacao, avaliacao);

            ViewData["AlunoPreenchido"] = false;
            // Aplicador vinculado a escolas só aplica nelas.
            var escolas = await _escopo.FiltrarAsync(_context.Escolas.AsNoTracking());
            ViewData["EscolaId"] = new SelectList(escolas.OrderBy(x => x.Nome), "Id", "Nome");
            ViewData["EtapaId"] = new SelectList(etapas, "Id", "Nome");
            return View();
        }

        [Authorize(AuthorizationConstants.Permissions.Selecao.View)]
        [HttpGet("[area]/[controller]/{alunoId}")]
        public async Task<IActionResult> Index(int? alunoId)
        {
            var avaliacao = HttpContext.Session.Obter<Avaliacao>(SessionConstants.Avaliacao);

            HttpContext.Session.Clear();
            HttpContext.Session.Set(SessionConstants.Avaliacao, avaliacao);

            var aluno = await (await _escopo.FiltrarAsync(_context.Alunos.AsNoTracking()))
                .Include(x => x.Turma)
                .ThenInclude(x => x.Sala)
                .ThenInclude(x => x.Escola)
                .Include(x => x.Turma)
                .ThenInclude(x => x.Etapa)
                .FirstOrDefaultAsync(x => x.Id == alunoId);

            ViewData["AlunoPreenchido"] = true;
            ViewData["Aluno"] = aluno;

            return View();
        }

        [Authorize(AuthorizationConstants.Permissions.Selecao.View)]
        [Route("[area]/[controller]")]
        [Route("[area]/[controller]/{alunoId}")]
        [HttpPost]
        public async Task<IActionResult> Index(int? alunoId, DashboardAplicadorViewModel dashboardAplicadorViewModel)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest();
            }

            // Escola, etapa e turma vêm do cadastro do aluno, não do formulário: antes, um aluno de
            // uma etapa podia ser enviado com outra e receber as questões erradas.
            var cadastro = await (await _escopo.FiltrarAsync(_context.Alunos.AsNoTracking()))
                .Where(x => x.Id == dashboardAplicadorViewModel.AlunoId)
                .Select(x => new { x.TurmaId, x.Turma.EtapaId, x.Turma.Sala.EscolaId })
                .FirstOrDefaultAsync();
            if (cadastro is null)
            {
                return BadRequest();
            }

            dashboardAplicadorViewModel.EscolaId = cadastro.EscolaId;
            dashboardAplicadorViewModel.EtapaId = cadastro.EtapaId;
            dashboardAplicadorViewModel.TurmaId = cadastro.TurmaId;

            // Existem: o cadastro do aluno acima já passou por elas.
            dashboardAplicadorViewModel.Escola = await _context.Escolas
                .AsNoTracking()
                .SingleAsync(x => x.Id == dashboardAplicadorViewModel.EscolaId);

            dashboardAplicadorViewModel.Etapa = await _context.Etapas
                .AsNoTracking()
                .Where(x => x.Id == dashboardAplicadorViewModel.EtapaId)
                .Select(x => new Etapa
                {
                    Id = x.Id,
                    Nome = x.Nome,
                    Normativa = x.Normativa,
                    SegmentoId = x.SegmentoId,
                    Segmento = x.Segmento
                })
                .SingleAsync();

            dashboardAplicadorViewModel.Turma = await _context.Turmas
                .AsNoTracking()
                .Include(x => x.Turno)
                .Where(x => x.Id == dashboardAplicadorViewModel.TurmaId)
                .Select(x => new Turma
                {
                    Id = x.Id,
                    Nome = x.Nome,
                    EtapaId = x.EtapaId,
                    FormaId = x.FormaId,
                    SalaId = x.SalaId,
                    TurnoId = x.TurnoId,
                    Turno = x.Turno,
                    Extinta = x.Extinta
                })
                .SingleAsync();

            dashboardAplicadorViewModel.Aluno = await _context.Alunos
                .AsNoTracking()
                .Where(x => x.Id == dashboardAplicadorViewModel.AlunoId)
                .Select(x => new Aluno
                {
                    Id = x.Id,
                    Nome = x.Nome,
                    Nascimento = x.Nascimento,
                    TurmaId = x.TurmaId
                })
                .SingleAsync();

            HttpContext.Session.Set(SessionConstants.Aluno, dashboardAplicadorViewModel);

            return RedirectToAction(nameof(Index), "Dashboard");
        }
    }
}