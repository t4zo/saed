using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using SAED.Core.Constants;
using SAED.Core.Entities;
using SAED.Persistence.Data;
using SAED.Web.Extensions;
using SAED.Web.Filters;
using System.Linq;
using System.Threading.Tasks;

namespace SAED.Web.Areas.Administrador.Controllers
{
    [Area(AuthorizationConstants.Areas.Administrador)]
    [RequerSelecao]
    public class AvaliacaoDisciplinasEtapasController : Controller
    {
        private readonly ApplicationDbContext _context;

        public AvaliacaoDisciplinasEtapasController(ApplicationDbContext context)
        {
            _context = context;
        }

        [Authorize(AuthorizationConstants.Permissions.AvaliacaoDisciplinasEtapas.View)]
        public async Task<IActionResult> Index()
        {
            var avaliacao = HttpContext.Session.Obter<Avaliacao>(SessionConstants.Avaliacao);
            var avaliacaoDisciplinasEtapas = await _context.AvaliacaoDisciplinasEtapas
                .AsNoTracking()
                .Include(x => x.Avaliacao)
                .Include(x => x.Disciplina)
                .Include(x => x.Etapa)
                .Where(x => x.AvaliacaoId == avaliacao.Id)
                .ToListAsync();

            return View(avaliacaoDisciplinasEtapas);
        }

        [Authorize(AuthorizationConstants.Permissions.AvaliacaoDisciplinasEtapas.Create)]
        public IActionResult Create()
        {
            ViewData["DisciplinaId"] = new SelectList(_context.Disciplinas, "Id", "Nome");
            ViewData["EtapaId"] = new SelectList(_context.Etapas, "Id", "Nome");

            return View();
        }

        [Authorize(AuthorizationConstants.Permissions.AvaliacaoDisciplinasEtapas.Create)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(AvaliacaoDisciplinaEtapa avaliacaoDisciplinaEtapa)
        {
            var avaliacao = HttpContext.Session.Obter<Avaliacao>(SessionConstants.Avaliacao);

            var avaliacaoDisciplinaEtapaExists = await _context.AvaliacaoDisciplinasEtapas
                .AsNoTracking()
                .AnyAsync(
                    x => x.AvaliacaoId == avaliacao.Id &&
                         x.DisciplinaId == avaliacaoDisciplinaEtapa.DisciplinaId &&
                         x.EtapaId == avaliacaoDisciplinaEtapa.EtapaId
                );

            if (!avaliacaoDisciplinaEtapaExists)
            {
                avaliacaoDisciplinaEtapa.AvaliacaoId = avaliacao.Id;
                await _context.AddAsync(avaliacaoDisciplinaEtapa);
            }

            await _context.SaveChangesAsync();

            return RedirectToAction(nameof(Index));
        }

        [Authorize(AuthorizationConstants.Permissions.AvaliacaoDisciplinasEtapas.Update)]
        public async Task<IActionResult> Edit(int disciplinaId, int etapaId)
        {
            var avaliacao = HttpContext.Session.Obter<Avaliacao>(SessionConstants.Avaliacao);

            var avaliacaoDisciplinaEtapa = await _context.AvaliacaoDisciplinasEtapas
                .Include(x => x.Disciplina)
                .Include(x => x.Etapa)
                .FirstOrDefaultAsync(
                    x => x.AvaliacaoId == avaliacao.Id &&
                         x.DisciplinaId == disciplinaId &&
                         x.EtapaId == etapaId
                );

            if (avaliacaoDisciplinaEtapa is null)
            {
                return NotFound();
            }

            ViewData["AvaliacaoId"] = new SelectList(_context.Avaliacoes, "Id", "Codigo", avaliacaoDisciplinaEtapa.AvaliacaoId);
            ViewData["DisciplinaId"] = new SelectList(_context.Disciplinas, "Id", "Nome", avaliacaoDisciplinaEtapa.DisciplinaId);
            ViewData["EtapaId"] = new SelectList(_context.Etapas, "Id", "Nome", avaliacaoDisciplinaEtapa.EtapaId);

            return View(avaliacaoDisciplinaEtapa);
        }

        [Authorize(AuthorizationConstants.Permissions.AvaliacaoDisciplinasEtapas.Update)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int disciplinaId, int etapaId, AvaliacaoDisciplinaEtapa avaliacaoDisciplinaEtapa)
        {
            var avaliacao = HttpContext.Session.Obter<Avaliacao>(SessionConstants.Avaliacao);
            avaliacaoDisciplinaEtapa.AvaliacaoId = avaliacao.Id;

            try
            {
                _context.Update(avaliacaoDisciplinaEtapa);
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                var entity = await _context.AvaliacaoDisciplinasEtapas
                    .FirstOrDefaultAsync(
                        x => x.AvaliacaoId == avaliacao.Id &&
                             x.DisciplinaId == disciplinaId &&
                             x.EtapaId == etapaId
                    );

                if (entity is null)
                {
                    return NotFound();
                }

                throw;
            }

            return RedirectToAction(nameof(Index));
        }

        // public async Task<IActionResult> Delete(int disciplinaId, int etapaId)
        // {
        //     var avaliacao = HttpContext.Session.Obter<Avaliacao>(SessionConstants.Avaliacao);
        //
        //     var avaliacaoDisciplinaEtapa = await _context.AvaliacaoDisciplinasEtapas
        //         .AsNoTracking()
        //         .FirstOrDefaultAsync(
        //             x => x.AvaliacaoId == avaliacao.Id &&
        //                  x.DisciplinaId == disciplinaId &&
        //                  x.EtapaId == etapaId
        //         );
        //
        //     if (avaliacaoDisciplinaEtapa is null)
        //     {
        //         return NotFound();
        //     }
        //
        //     return View(avaliacaoDisciplinaEtapa);
        // }

        [Authorize(AuthorizationConstants.Permissions.AvaliacaoDisciplinasEtapas.Delete)]
        [HttpPost]
        [ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int disciplinaId, int etapaId)
        {
            var avaliacao = HttpContext.Session.Obter<Avaliacao>(SessionConstants.Avaliacao);

            var avaliacaoDisciplinaEtapa =
                await _context.AvaliacaoDisciplinasEtapas.FirstOrDefaultAsync(
                    x => x.AvaliacaoId == avaliacao.Id &&
                         x.DisciplinaId == disciplinaId &&
                         x.EtapaId == etapaId
                );

            if (avaliacaoDisciplinaEtapa is null)
            {
                return NotFound();
            }

            _context.Remove(avaliacaoDisciplinaEtapa);
            await _context.SaveChangesAsync();

            return RedirectToAction(nameof(Index));
        }
    }
}