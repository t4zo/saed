using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SAED.Core.Entities;
using SAED.Persistence.Data;
using SAED.Web.Services;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using static SAED.Core.Constants.AuthorizationConstants;

namespace SAED.Web.Areas.Api.Controllers
{
    public class TurmasController : BaseApiController
    {
        private readonly ApplicationDbContext _context;
        private readonly EscopoEscolas _escopo;

        public TurmasController(ApplicationDbContext context, EscopoEscolas escopo)
        {
            _context = context;
            _escopo = escopo;
        }

        [Authorize(Permissions.Selecao.View)]
        public async Task<ActionResult> Get(int escolaId, int etapaId)
        {
            var turmas = await (await _escopo.FiltrarAsync(_context.Turmas.AsNoTracking()))
                .Where(x => x.Sala.EscolaId == escolaId && x.EtapaId == etapaId)
                .OrderBy(x => x.Nome)
                .Select(x => new { x.Id, x.Nome })
                .ToListAsync();

            return Ok(JsonSerializer.Serialize(turmas));
        }

        [Authorize(Permissions.Salas.View)]
        [HttpGet("{salaId}")]
        public async Task<ActionResult> Get(int salaId)
        {
            var turmas = await (await _escopo.FiltrarAsync(_context.Turmas.AsNoTracking()))
                .Where(x => x.SalaId == salaId)
                .OrderBy(x => x.Nome)
                .Select(x => new { x.Id, x.Nome })
                .ToListAsync();

            return Ok(JsonSerializer.Serialize(turmas));
        }
    }
}