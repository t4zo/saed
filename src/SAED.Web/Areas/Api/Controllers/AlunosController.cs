using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SAED.Core.Constants;
using SAED.Core.Entities;
using SAED.Persistence.Data;
using SAED.Web.Extensions;
using SAED.Web.Filters;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using static SAED.Core.Constants.AuthorizationConstants;

namespace SAED.Web.Areas.Api.Controllers
{
    public class AlunosController : BaseApiController
    {
        private readonly ApplicationDbContext _context;

        public AlunosController(ApplicationDbContext context)
        {
            _context = context;
        }

        [RequerSelecao]
        [Authorize(Permissions.Selecao.View)]
        public async Task<ActionResult<IEnumerable<Aluno>>> Get(int turmaId)
        {
            var avaliacao = HttpContext.Session.Get<Avaliacao>(SessionConstants.Avaliacao);

            var alunosRespondidos = await _context.RespostaAlunos
                .AsNoTracking()
                .Include(x => x.Aluno)
                //.ThenInclude(x => x.Turma)
                .Where(x => x.Aluno.TurmaId == turmaId && x.AvaliacaoId == avaliacao.Id)
                .Select(x => x.Aluno)
                .Distinct()
                .ToListAsync();

            if (alunosRespondidos is null)
            {
                return NotFound();
            }

            var todosAlunos = await _context.Alunos
                .AsNoTracking()
                .Where(x => x.TurmaId == turmaId)
                .ToListAsync();

            var alunos = todosAlunos.Except(alunosRespondidos).ToList();

            // Quem começou e não concluiu continua na lista, marcado, para retomar a prova.
            var emAndamento = await _context.RespostasEmAndamento
                .Where(x => x.AvaliacaoId == avaliacao.Id && x.Aluno.TurmaId == turmaId)
                .Select(x => x.AlunoId)
                .Distinct()
                .ToListAsync();
            foreach (var aluno in alunos.Where(x => emAndamento.Contains(x.Id)))
            {
                aluno.Nome += " (prova em andamento)";
            }

            return Ok(JsonSerializer.Serialize(alunos));
        }
    }
}