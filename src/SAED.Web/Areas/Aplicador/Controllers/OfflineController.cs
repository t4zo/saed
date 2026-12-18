using System.Globalization;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SAED.Core.Constants;
using SAED.Core.Entities;
using SAED.Persistence.Data;
using SAED.Web.Extensions;
using SAED.Web.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace SAED.Web.Areas.Aplicador.Controllers
{
    // Aplicação sem internet. Com conexão, o aplicador baixa a turma (alunos e questões) para o
    // navegador (IndexedDB); a página fica guardada pelo service worker e abre sem rede. As
    // respostas ficam no aparelho e são enviadas para "sincronizar" quando a conexão volta.
    [Area(AuthorizationConstants.Areas.Aplicador)]
    [Route("aplicador/offline")]
    [Authorize(AuthorizationConstants.Permissions.Aplicacao.Create)]
    public class OfflineController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly AplicacaoDeProvas _aplicacao;
        private readonly EscopoEscolas _escopo;
        private readonly IAntiforgery _antiforgery;
        private readonly ILogger<OfflineController> _logger;

        public OfflineController(ApplicationDbContext context, AplicacaoDeProvas aplicacao, EscopoEscolas escopo,
            IAntiforgery antiforgery, ILogger<OfflineController> logger)
        {
            _context = context;
            _aplicacao = aplicacao;
            _escopo = escopo;
            _antiforgery = antiforgery;
            _logger = logger;
        }

        public record RespostaOffline(int QuestaoId, int AlternativaId);

        public record Sincronizacao(int AvaliacaoId, int AlunoId, List<RespostaOffline> Respostas, bool Concluir);

        // A página abre sem avaliação escolhida: no dia seguinte, o aplicador só quer sincronizar.
        // Com avaliação escolhida, mostra também o formulário para baixar turmas.
        [HttpGet("")]
        public async Task<IActionResult> Index()
        {
            var avaliacao = HttpContext.Session.Get<Avaliacao>(SessionConstants.Avaliacao);
            ViewData["Avaliacao"] = avaliacao;

            if (avaliacao is not null)
            {
                var escolas = await _escopo.FiltrarAsync(_context.Escolas.AsNoTracking());
                ViewData["EscolaId"] = new SelectList(await escolas.OrderBy(x => x.Nome).ToListAsync(), "Id", "Nome");
            }

            return View();
        }

        // Tudo o que a aplicação da turma precisa, na avaliação escolhida.
        [HttpGet("pacote")]
        public async Task<IActionResult> Pacote(int turmaId)
        {
            var avaliacao = HttpContext.Session.Get<Avaliacao>(SessionConstants.Avaliacao);
            if (avaliacao is null)
            {
                return BadRequest(new { erro = "Escolha a avaliação antes de baixar a turma." });
            }

            var turma = await (await _escopo.FiltrarAsync(_context.Turmas.AsNoTracking()))
                .Where(x => x.Id == turmaId && !x.Extinta)
                .Select(x => new { x.Id, x.Nome, x.EtapaId, Etapa = x.Etapa.Nome, Escola = x.Sala.Escola.Nome })
                .FirstOrDefaultAsync();
            if (turma is null)
            {
                return NotFound(new { erro = "Turma não encontrada." });
            }

            var questoes = await _aplicacao.QuestoesAsync(avaliacao.Id, turma.EtapaId);
            if (questoes.Count == 0)
            {
                return BadRequest(new { erro = "Esta avaliação não tem questões para a etapa desta turma." });
            }

            var alunos = await _context.Alunos
                .AsNoTracking()
                .Where(x => x.TurmaId == turma.Id)
                .OrderBy(x => x.Nome)
                .Select(x => new
                {
                    x.Id,
                    x.Nome,
                    Concluida = _context.RespostaAlunos.Any(r => r.AvaliacaoId == avaliacao.Id && r.AlunoId == x.Id),
                })
                .ToListAsync();

            // Quem já começou online continua de onde parou.
            var emAndamento = (await _context.RespostasEmAndamento
                    .AsNoTracking()
                    .Where(x => x.AvaliacaoId == avaliacao.Id && x.Aluno.TurmaId == turma.Id)
                    .Select(x => new { x.AlunoId, x.QuestaoId, x.AlternativaId })
                    .ToListAsync())
                .GroupBy(x => x.AlunoId)
                .ToDictionary(g => g.Key, g => g.ToDictionary(x => x.QuestaoId.ToString(CultureInfo.InvariantCulture), x => x.AlternativaId));

            _logger.LogInformation("{Usuario} baixou a turma {TurmaId} da avaliação {AvaliacaoId} para aplicar sem internet",
                User.Identity?.Name, turma.Id, avaliacao.Id);

            Response.Headers.CacheControl = "no-store";
            return Json(new
            {
                versao = 1,
                avaliacao = new { avaliacao.Id, avaliacao.Codigo },
                turma = new { turma.Id, turma.Nome, turma.Escola, turma.Etapa },
                baixadoEm = DateTime.UtcNow,
                questoes = questoes.Select(q => new
                {
                    q.Id,
                    q.Item,
                    DisciplinaId = q.Descritor.Tema.DisciplinaId,
                    Disciplina = q.Descritor.Tema.Disciplina.Nome,
                    q.Enunciado,
                    Alternativas = q.Alternativas.Select(a => new { a.Id, a.Descricao }),
                }),
                alunos = alunos.Select(a => new
                {
                    a.Id,
                    a.Nome,
                    a.Concluida,
                    Respostas = emAndamento.GetValueOrDefault(a.Id) ?? new Dictionary<string, int>(),
                }),
            });
        }

        // Token novo antes de cada sincronização: o da página guardada pode ser de outra sessão.
        [HttpGet("token")]
        public IActionResult Token()
        {
            Response.Headers.CacheControl = "no-store";
            return Json(new { token = _antiforgery.GetAndStoreTokens(HttpContext).RequestToken });
        }

        // Grava as respostas de um aluno e, se pedido, conclui a prova. Pode ser repetido sem
        // efeito colateral: as respostas são substituídas e uma prova concluída não muda mais.
        [HttpPost("sincronizar")]
        public async Task<IActionResult> Sincronizar([FromBody] Sincronizacao pedido)
        {
            if (pedido is null)
            {
                return BadRequest(new { erro = "Pedido vazio." });
            }

            var aluno = await (await _escopo.FiltrarAsync(_context.Alunos.AsNoTracking()))
                .Where(x => x.Id == pedido.AlunoId)
                .Select(x => new { x.Id, x.Turma.EtapaId })
                .FirstOrDefaultAsync();
            if (aluno is null || !await _context.Avaliacoes.AnyAsync(x => x.Id == pedido.AvaliacaoId))
            {
                return NotFound(new { erro = "Aluno ou avaliação não encontrados." });
            }

            if (await _aplicacao.FinalizadaAsync(pedido.AvaliacaoId, aluno.Id))
            {
                return Json(new { situacao = "jaConcluida" });
            }

            var questoes = (await _aplicacao.QuestoesAsync(pedido.AvaliacaoId, aluno.EtapaId)).ToDictionary(x => x.Id);
            var respostas = pedido.Respostas ?? new List<RespostaOffline>();
            if (respostas.Any(r => !questoes.TryGetValue(r.QuestaoId, out var questao) || questao.Alternativas.All(a => a.Id != r.AlternativaId)))
            {
                return BadRequest(new { erro = "Resposta de questão ou alternativa que não é desta prova." });
            }

            foreach (var resposta in respostas.GroupBy(r => r.QuestaoId).Select(g => g.Last()))
            {
                await _aplicacao.GravarAsync(pedido.AvaliacaoId, aluno.Id, resposta.QuestaoId, resposta.AlternativaId);
            }

            if (!pedido.Concluir)
            {
                return Json(new { situacao = "gravada", respondidas = respostas.Count });
            }

            var resultado = await _aplicacao.ConcluirAsync(pedido.AvaliacaoId, aluno.Id);
            _logger.LogInformation("{Usuario} sincronizou a prova do aluno {AlunoId} na avaliação {AvaliacaoId}: {Situacao}",
                User.Identity?.Name, aluno.Id, pedido.AvaliacaoId, resultado.Situacao);

            return Json(new
            {
                situacao = resultado.Situacao switch
                {
                    AplicacaoDeProvas.Conclusao.Concluida => "concluida",
                    AplicacaoDeProvas.Conclusao.JaConcluida => "jaConcluida",
                    _ => "semRespostas",
                },
                respondidas = resultado.Respondidas,
            });
        }
    }
}
