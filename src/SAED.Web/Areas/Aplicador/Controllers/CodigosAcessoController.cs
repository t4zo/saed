using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SAED.Core.Constants;
using SAED.Core.Entities;
using SAED.Persistence.Data;
using SAED.Web.Areas.Aplicador.ViewModels;
using SAED.Web.Extensions;
using SAED.Web.Filters;
using SAED.Web.Services;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace SAED.Web.Areas.Aplicador.Controllers
{
    // O aplicador escolhe a turma e gera um código por aluno para a avaliação escolhida. Os
    // códigos aparecem uma vez, para imprimir e entregar; o aluno entra em /aluno com CPF e código.
    [Area(AuthorizationConstants.Areas.Aplicador)]
    [Authorize(AuthorizationConstants.Permissions.CodigosAcesso.Create)]
    [RequerSelecao]
    [AuditoriaDadosPessoais]
    public class CodigosAcessoController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly CodigosDeAcesso _codigos;
        private readonly EscopoEscolas _escopo;
        private readonly ILogger<CodigosAcessoController> _logger;

        public CodigosAcessoController(ApplicationDbContext context, CodigosDeAcesso codigos, EscopoEscolas escopo, ILogger<CodigosAcessoController> logger)
        {
            _context = context;
            _codigos = codigos;
            _escopo = escopo;
            _logger = logger;
        }

        public async Task<IActionResult> Index(int? escolaId, int? etapaId, int? turmaId)
        {
            return View(await MontarAsync(escolaId, etapaId, turmaId, 4));
        }

        // Gera os códigos da turma (alunoId: só de um aluno, para quem perdeu o papel).
        [HttpPost]
        public async Task<IActionResult> Gerar(int escolaId, int etapaId, int turmaId, int horas, int? alunoId)
        {
            if (!CodigosAcessoViewModel.ValidadesEmHoras.Contains(horas))
            {
                return BadRequest();
            }

            var modelo = await MontarAsync(escolaId, etapaId, turmaId, horas);
            if (modelo.TurmaId is null)
            {
                return BadRequest();
            }

            var alunos = modelo.Alunos.Where(x => !x.Concluida && (alunoId is null || x.Id == alunoId)).ToList();
            if (alunos.Count == 0)
            {
                ModelState.AddModelError(string.Empty, "Nenhum aluno desta turma está sem a prova concluída.");
                return View(nameof(Index), modelo);
            }

            var avaliacao = HttpContext.Session.Obter<Avaliacao>(SessionConstants.Avaliacao);
            var gerados = await _codigos.GerarAsync(avaliacao.Id, alunos.Select(x => x.Id).ToList(), TimeSpan.FromHours(horas));
            _logger.LogInformation("{Usuario} gerou {Quantidade} códigos de acesso para a turma {TurmaId} na avaliação {AvaliacaoId}",
                User.Identity?.Name, gerados.Count, turmaId, avaliacao.Id);

            var nomes = alunos.ToDictionary(x => x.Id, x => x.Nome);
            modelo = await MontarAsync(escolaId, etapaId, turmaId, horas);
            modelo.Gerados = gerados
                .Select(x => new CodigoImpresso(nomes[x.AlunoId], x.Codigo, x.ValidoAte.ParaHorarioLocal()))
                .OrderBy(x => x.Nome, StringComparer.CurrentCulture)
                .ToList();
            modelo.Endereco = $"{Request.Scheme}://{Request.Host}/aluno";

            // Os códigos só existem nesta resposta: nada de cache no navegador ou em proxies.
            Response.Headers.CacheControl = "no-store";
            return View(nameof(Index), modelo);
        }

        private async Task<CodigosAcessoViewModel> MontarAsync(int? escolaId, int? etapaId, int? turmaId, int horas)
        {
            var avaliacao = HttpContext.Session.Obter<Avaliacao>(SessionConstants.Avaliacao);
            var modelo = new CodigosAcessoViewModel { Avaliacao = avaliacao.Codigo, Horas = horas };

            var escolas = await (await _escopo.FiltrarAsync(_context.Escolas.AsNoTracking()))
                .OrderBy(x => x.Nome)
                .Select(x => new { x.Id, x.Nome })
                .ToListAsync();
            modelo.EscolaId = escolas.Any(x => x.Id == escolaId) ? escolaId : null;
            modelo.Escolas = escolas.Select(x => new SelectListItem(x.Nome, x.Id.ToString(CultureInfo.InvariantCulture), x.Id == modelo.EscolaId)).ToList();

            // Só as etapas que fazem esta avaliação.
            var etapas = await _context.AvaliacaoDisciplinasEtapas
                .AsNoTracking()
                .Where(x => x.AvaliacaoId == avaliacao.Id)
                .Select(x => new { x.Etapa.Id, x.Etapa.Nome })
                .Distinct()
                .OrderBy(x => x.Nome)
                .ToListAsync();
            modelo.EtapaId = etapas.Any(x => x.Id == etapaId) ? etapaId : null;
            modelo.Etapas = etapas.Select(x => new SelectListItem(x.Nome, x.Id.ToString(CultureInfo.InvariantCulture), x.Id == modelo.EtapaId)).ToList();

            if (modelo.EscolaId is null || modelo.EtapaId is null)
            {
                return modelo;
            }

            var turmas = await _context.Turmas
                .AsNoTracking()
                .Where(x => x.Sala.EscolaId == modelo.EscolaId && x.EtapaId == modelo.EtapaId && !x.Extinta)
                .OrderBy(x => x.Nome)
                .Select(x => new { x.Id, x.Nome })
                .ToListAsync();
            modelo.TurmaId = turmas.Any(x => x.Id == turmaId) ? turmaId : null;
            modelo.Turmas = turmas.Select(x => new SelectListItem(x.Nome, x.Id.ToString(CultureInfo.InvariantCulture), x.Id == modelo.TurmaId)).ToList();

            if (modelo.TurmaId is null)
            {
                return modelo;
            }

            modelo.Turma = $"{escolas.First(x => x.Id == modelo.EscolaId).Nome} › {etapas.First(x => x.Id == modelo.EtapaId).Nome} › {turmas.First(x => x.Id == modelo.TurmaId).Nome}";

            var agora = DateTime.UtcNow;
            var alunos = await _context.Alunos
                .AsNoTracking()
                .Where(x => x.TurmaId == modelo.TurmaId)
                .OrderBy(x => x.Nome)
                .Select(x => new
                {
                    x.Id,
                    x.Nome,
                    Concluida = _context.RespostaAlunos.Any(r => r.AvaliacaoId == avaliacao.Id && r.AlunoId == x.Id),
                    Codigo = _context.CodigosAcesso
                        .Where(c => c.AvaliacaoId == avaliacao.Id && c.AlunoId == x.Id && c.ValidoAte > agora)
                        .Select(c => new { c.ValidoAte, c.Tentativas })
                        .FirstOrDefault(),
                })
                .ToListAsync();

            modelo.Alunos = alunos
                .Select(x => new AlunoCodigo(x.Id, x.Nome, x.Concluida, x.Codigo?.ValidoAte.ParaHorarioLocal(),
                    x.Codigo is not null && x.Codigo.Tentativas >= CodigoAcesso.MaximoTentativas))
                .ToList();

            return modelo;
        }
    }
}
