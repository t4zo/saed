using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SAED.Core.Constants;
using SAED.Core.Entities;
using SAED.Persistence.Data;
using SAED.Web.Services;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace SAED.Web.Areas.Administrador.Controllers
{
    [Area(AuthorizationConstants.Areas.Administrador)]
    [Authorize(AuthorizationConstants.Permissions.Relatorios.View)]
    public partial class RelatoriosController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly EscopoEscolas _escopo;

        public RelatoriosController(ApplicationDbContext context, EscopoEscolas escopo)
        {
            _context = context;
            _escopo = escopo;
        }

        public IActionResult Index()
        {
            return View();
        }

        // Carrega as respostas da avaliação com o mesmo grafo que os relatórios usam
        // (Alternativa.Questao.Descritor.Tema.Disciplina e Aluno.Turma.Etapa/Sala.Escola.Distrito),
        // mas em três consultas pequenas em vez de um JOIN de 8 tabelas por resposta:
        // as respostas vêm só com os ids, e alternativas e alunos são carregados uma vez
        // e compartilhados entre todas as respostas.
        private async Task<List<RespostaAluno>> CarregarRespostasAsync(int avaliacaoId)
        {
            // Usuário vinculado a escolas só vê as respostas dos alunos delas.
            var respostasDaAvaliacao = await _escopo.FiltrarAsync(_context.RespostaAlunos.Where(x => x.AvaliacaoId == avaliacaoId));

            var alternativas = await _context.Alternativas
                .AsNoTrackingWithIdentityResolution()
                .Include(x => x.Questao)
                .ThenInclude(x => x.Descritor)
                .ThenInclude(x => x.Tema)
                .ThenInclude(x => x.Disciplina)
                .Where(x => respostasDaAvaliacao.Any(r => r.AlternativaId == x.Id))
                .ToDictionaryAsync(x => x.Id);

            var alunos = await _context.Alunos
                .AsNoTrackingWithIdentityResolution()
                .Include(x => x.Turma)
                .ThenInclude(x => x.Etapa)
                .Include(x => x.Turma)
                .ThenInclude(x => x.Sala)
                .ThenInclude(x => x.Escola)
                .ThenInclude(x => x.Distrito)
                .Where(x => respostasDaAvaliacao.Any(r => r.AlunoId == x.Id))
                .ToDictionaryAsync(x => x.Id);

            var ids = await respostasDaAvaliacao
                .AsNoTracking()
                .Select(x => new { x.AlunoId, x.AlternativaId })
                .ToListAsync();

            return ids.Select(x => new RespostaAluno
            {
                AvaliacaoId = avaliacaoId,
                AlunoId = x.AlunoId,
                Aluno = alunos[x.AlunoId],
                AlternativaId = x.AlternativaId,
                Alternativa = alternativas[x.AlternativaId],
            }).ToList();
        }
    }
}
