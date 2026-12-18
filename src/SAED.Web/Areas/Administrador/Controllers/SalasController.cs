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
    // Usuário vinculado a escolas só vê e cadastra salas delas (EscopoEscolas).
    [Area(AuthorizationConstants.Areas.Administrador)]
    public class SalasController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly EscopoEscolas _escopo;

        public SalasController(ApplicationDbContext context, EscopoEscolas escopo)
        {
            _context = context;
            _escopo = escopo;
        }

        [Authorize(AuthorizationConstants.Permissions.Salas.View)]
        public async Task<IActionResult> Index(int? escolaId)
        {
            var query = await _escopo.FiltrarAsync(_context.Salas.AsNoTracking());

            if (escolaId.HasValue)
            {
                query = query.Where(x => x.EscolaId == escolaId);
            }

            var salas = await query.Include(s => s.Escola).ToListAsync();

            ViewBag.EscolaId = new SelectList(await EscolasAsync(), "Id", "Nome", escolaId);

            return View(salas);
        }

        [Authorize(AuthorizationConstants.Permissions.Salas.Create)]
        public async Task<IActionResult> Create()
        {
            ViewData["EscolaId"] = new SelectList(await EscolasAsync(), "Id", "Nome");
            return View();
        }

        [Authorize(AuthorizationConstants.Permissions.Salas.Create)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Sala sala)
        {
            if (!await _escopo.PermiteEscolaAsync(sala.EscolaId))
            {
                return NotFound();
            }

            if (ModelState.IsValid)
            {
                _context.Add(sala);
                await _context.SaveChangesAsync();

                return RedirectToAction(nameof(Index));
            }

            ViewData["EscolaId"] = new SelectList(await EscolasAsync(), "Id", "Nome", sala.EscolaId);

            return View(sala);
        }

        [Authorize(AuthorizationConstants.Permissions.Salas.Update)]
        public async Task<IActionResult> Edit(int id)
        {
            var sala = await (await _escopo.FiltrarAsync(_context.Salas.AsNoTracking())).FirstOrDefaultAsync(x => x.Id == id);

            if (sala is null)
            {
                return NotFound();
            }

            ViewData["EscolaId"] = new SelectList(await EscolasAsync(), "Id", "Nome", sala.EscolaId);

            return View(sala);
        }

        [Authorize(AuthorizationConstants.Permissions.Salas.Update)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, Sala sala)
        {
            if (id != sala.Id || !await _escopo.PermiteSalaAsync(id) || !await _escopo.PermiteEscolaAsync(sala.EscolaId))
            {
                return NotFound();
            }

            if (ModelState.IsValid)
            {
                try
                {
                    _context.Update(sala);
                    await _context.SaveChangesAsync();
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!_context.Salas.Any(e => e.Id == id))
                    {
                        return NotFound();
                    }

                    throw;
                }

                return RedirectToAction(nameof(Index));
            }

            ViewData["EscolaId"] = new SelectList(await EscolasAsync(), "Id", "Nome", sala.EscolaId);

            return View(sala);
        }

        [Authorize(AuthorizationConstants.Permissions.Salas.Delete)]
        public async Task<IActionResult> Delete(int id)
        {
            var sala = await (await _escopo.FiltrarAsync(_context.Salas.AsNoTracking()))
                .Include(s => s.Escola)
                .FirstOrDefaultAsync(m => m.Id == id);

            if (sala is null)
            {
                return NotFound();
            }

            return View(sala);
        }

        [Authorize(AuthorizationConstants.Permissions.Salas.Delete)]
        [HttpPost]
        [ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var sala = await (await _escopo.FiltrarAsync(_context.Salas)).FirstOrDefaultAsync(x => x.Id == id);
            if (sala is null)
            {
                return NotFound();
            }

            _context.Salas.Remove(sala);
            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }

        private async Task<IQueryable<Escola>> EscolasAsync() =>
            (await _escopo.FiltrarAsync(_context.Escolas.AsNoTracking())).OrderBy(x => x.Nome);
    }
}
