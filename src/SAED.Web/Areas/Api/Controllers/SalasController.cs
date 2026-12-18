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
    public class SalasController : BaseApiController
    {
        private readonly ApplicationDbContext _context;
        private readonly EscopoEscolas _escopo;

        public SalasController(ApplicationDbContext context, EscopoEscolas escopo)
        {
            _context = context;
            _escopo = escopo;
        }

        [Authorize(Permissions.Salas.View)]
        public async Task<ActionResult> Get(int escolaId)
        {
            // Só o que a lista precisa (Id, Nome), e só das escolas do usuário.
            var salas = await (await _escopo.FiltrarAsync(_context.Salas.AsNoTracking()))
                .Where(x => x.EscolaId == escolaId)
                .OrderBy(x => x.Nome)
                .Select(x => new { x.Id, x.Nome })
                .ToListAsync();

            return Ok(JsonSerializer.Serialize(salas));
        }
    }
}