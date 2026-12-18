using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using SAED.Core.Constants;
using SAED.Core.Entities;
using SAED.Persistence.Data;
using SAED.Web.Services;
using System.Linq;
using System.Threading.Tasks;

namespace SAED.Web.Areas.Administrador.Controllers
{
    // Usuário vinculado a escolas só vê e cadastra turmas delas (EscopoEscolas).
    [Area(AuthorizationConstants.Areas.Administrador)]
    public class TurmasController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly EscopoEscolas _escopo;

        public TurmasController(ApplicationDbContext context, EscopoEscolas escopo)
        {
            _context = context;
            _escopo = escopo;
        }

        [Authorize(AuthorizationConstants.Permissions.Turmas.View)]
        public async Task<IActionResult> Index(int? escolaId, int? etapaId)
        {
            // Os filtros vão para o SQL: antes todas as turmas eram carregadas e filtradas em memória.
            var query = await _escopo.FiltrarAsync(_context.Turmas.AsNoTracking());

            if (escolaId.HasValue)
            {
                query = query.Where(x => x.Sala.EscolaId == escolaId);
            }

            if (etapaId.HasValue)
            {
                query = query.Where(x => x.EtapaId == etapaId);
            }

            var turmas = await query
                .Include(t => t.Etapa)
                .Include(t => t.Forma)
                .Include(t => t.Sala)
                .ThenInclude(x => x.Escola)
                .Include(t => t.Turno)
                .ToListAsync();

            ViewBag.Escolas = new SelectList(await EscolasAsync(), "Id", "Nome", escolaId);
            ViewBag.Etapas = new SelectList(_context.Etapas.OrderBy(x => x.Nome), "Id", "Nome", etapaId);

            return View(turmas);
        }

        [Authorize(AuthorizationConstants.Permissions.Turmas.Create)]
        public async Task<IActionResult> Create()
        {
            await PreencherListasAsync(null, null);
            return View();
        }

        [Authorize(AuthorizationConstants.Permissions.Turmas.Create)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Turma turma)
        {
            if (turma.SalaId == 0)
            {
                ModelState.AddModelError("", "Escola e/ou Sala inválido(s)");
                await PreencherListasAsync(turma, null);
                return View(turma);
            }

            if (!await _escopo.PermiteSalaAsync(turma.SalaId))
            {
                return NotFound();
            }

            if (ModelState.IsValid)
            {
                _context.Add(turma);
                await _context.SaveChangesAsync();

                return RedirectToAction(nameof(Index));
            }

            await PreencherListasAsync(turma, await EscolaDaSalaAsync(turma.SalaId));
            return View(turma);
        }

        [Authorize(AuthorizationConstants.Permissions.Turmas.Update)]
        public async Task<IActionResult> Edit(int id)
        {
            var turma = await (await _escopo.FiltrarAsync(_context.Turmas.AsNoTracking()))
                .Include(x => x.Sala)
                .FirstOrDefaultAsync(x => x.Id == id);

            if (turma is null)
            {
                return NotFound();
            }

            await PreencherListasAsync(turma, turma.Sala.EscolaId);
            return View(turma);
        }

        [Authorize(AuthorizationConstants.Permissions.Turmas.Update)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, Turma turma)
        {
            if (id != turma.Id || !await _escopo.PermiteTurmaAsync(id))
            {
                return NotFound();
            }

            if (turma.SalaId == 0)
            {
                ModelState.AddModelError("", "Escola e/ou Sala inválido(s)");
                await PreencherListasAsync(turma, null);
                return View(turma);
            }

            if (!await _escopo.PermiteSalaAsync(turma.SalaId))
            {
                return NotFound();
            }

            if (ModelState.IsValid)
            {
                try
                {
                    _context.Update(turma);
                    await _context.SaveChangesAsync();
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!_context.Turmas.Any(e => e.Id == id))
                    {
                        return NotFound();
                    }

                    throw;
                }

                return RedirectToAction(nameof(Index));
            }

            await PreencherListasAsync(turma, await EscolaDaSalaAsync(turma.SalaId));
            return View(turma);
        }

        [Authorize(AuthorizationConstants.Permissions.Turmas.Delete)]
        public async Task<IActionResult> Delete(int id)
        {
            var turma = await (await _escopo.FiltrarAsync(_context.Turmas.AsNoTracking()))
                .Include(t => t.Etapa)
                .Include(t => t.Forma)
                .Include(t => t.Sala)
                .Include(t => t.Turno)
                .FirstOrDefaultAsync(m => m.Id == id);

            if (turma is null)
            {
                return NotFound();
            }

            return View(turma);
        }

        [Authorize(AuthorizationConstants.Permissions.Turmas.Delete)]
        [HttpPost]
        [ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var turma = await (await _escopo.FiltrarAsync(_context.Turmas)).FirstOrDefaultAsync(x => x.Id == id);
            if (turma is null)
            {
                return NotFound();
            }

            _context.Turmas.Remove(turma);
            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }

        private async Task<IQueryable<Escola>> EscolasAsync() =>
            (await _escopo.FiltrarAsync(_context.Escolas.AsNoTracking())).OrderBy(x => x.Nome);

        private Task<int?> EscolaDaSalaAsync(int salaId) =>
            _context.Salas.Where(x => x.Id == salaId).Select(x => (int?)x.EscolaId).FirstOrDefaultAsync();

        // Escola e salas só das escolas do usuário; com uma escola escolhida, só as salas dela.
        private async Task PreencherListasAsync(Turma? turma, int? escolaId)
        {
            var salas = await _escopo.FiltrarAsync(_context.Salas.AsNoTracking());
            if (escolaId is not null)
            {
                salas = salas.Where(x => x.EscolaId == escolaId);
            }

            ViewData["EscolaId"] = new SelectList(await EscolasAsync(), "Id", "Nome", escolaId);
            ViewData["SalaId"] = new SelectList(salas.OrderBy(x => x.Nome), "Id", "Nome", turma?.SalaId);
            ViewData["EtapaId"] = new SelectList(_context.Etapas, "Id", "Nome", turma?.EtapaId);
            ViewData["FormaId"] = new SelectList(_context.Formas, "Id", "Nome", turma?.FormaId);
            ViewData["TurnoId"] = new SelectList(_context.Turnos, "Id", "Nome", turma?.TurnoId);
        }
    }
}
