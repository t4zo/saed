using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SAED.Core.Constants;
using SAED.Core.Entities;
using SAED.Persistence.Data;
using SAED.Web.Services;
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
        private readonly EscopoEscolas _escopo;

        public AlunosController(ApplicationDbContext context, EscopoEscolas escopo)
        {
            _context = context;
            _escopo = escopo;
        }

        [RequerSelecao]
        [Authorize(Permissions.Selecao.View)]
        public async Task<ActionResult> Get(int turmaId)
        {
            var avaliacao = HttpContext.Session.Obter<Avaliacao>(SessionConstants.Avaliacao);

            // Só Id e Nome: a lista da seleção não precisa de CPF nem de data de nascimento.
            // Quem já concluiu sai da lista; quem começou e não concluiu fica, marcado, para retomar.
            var alunos = await (await _escopo.FiltrarAsync(_context.Alunos.AsNoTracking()))
                .Where(x => x.TurmaId == turmaId)
                .Where(x => !_context.RespostaAlunos.Any(r => r.AvaliacaoId == avaliacao.Id && r.AlunoId == x.Id))
                .OrderBy(x => x.Nome)
                .Select(x => new
                {
                    x.Id,
                    Nome = _context.RespostasEmAndamento.Any(r => r.AvaliacaoId == avaliacao.Id && r.AlunoId == x.Id)
                        ? x.Nome + " (prova em andamento)"
                        : x.Nome,
                })
                .ToListAsync();

            return Ok(JsonSerializer.Serialize(alunos));
        }
    }
}