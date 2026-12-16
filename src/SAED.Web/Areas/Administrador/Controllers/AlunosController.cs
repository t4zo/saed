using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using SAED.Core.Constants;
using SAED.Core.Entities;
using SAED.Persistence.Data;
using SAED.Persistence.Identity;
using SAED.Web.Filters;
using SAED.Web.Services;
using System.Linq;
using System.Threading.Tasks;

namespace SAED.Web.Areas.Administrador.Controllers
{
    [Area(AuthorizationConstants.Areas.Administrador)]
    [AuditoriaDadosPessoais]
    public class AlunosController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly UserService _userService;
        private readonly EscopoEscolas _escopo;

        public AlunosController(ApplicationDbContext context, UserManager<ApplicationUser> userManager, UserService userService, EscopoEscolas escopo)
        {
            _context = context;
            _userManager = userManager;
            _userService = userService;
            _escopo = escopo;
        }

        [Authorize(AuthorizationConstants.Permissions.Alunos.View)]
        public async Task<IActionResult> Index(int? escolaId, int? etapaId)
        {
            // Os filtros vão para o SQL: antes todos os alunos eram carregados e filtrados em memória.
            // Usuário vinculado a escolas só vê os alunos delas.
            var query = await _escopo.FiltrarAsync(_context.Alunos.AsNoTracking());

            if (escolaId.HasValue)
            {
                query = query.Where(x => x.Turma.Sala.EscolaId == escolaId);
            }

            if (etapaId.HasValue)
            {
                query = query.Where(x => x.Turma.EtapaId == etapaId);
            }

            var alunos = await query
                .Include(a => a.Turma)
                .ThenInclude(x => x.Etapa)
                .Include(x => x.Turma)
                .ThenInclude(x => x.Sala)
                .ThenInclude(x => x.Escola)
                .ToListAsync();

            var escolas = await _escopo.FiltrarAsync(_context.Escolas.AsNoTracking());
            ViewBag.Escolas = new SelectList(await escolas.OrderBy(x => x.Nome).ToListAsync(), "Id", "Nome", escolaId);
            ViewBag.Etapas = new SelectList(_context.Etapas.OrderBy(x => x.Nome), "Id", "Nome", etapaId);

            return View(alunos);
        }

        [Authorize(AuthorizationConstants.Permissions.Alunos.Create)]
        public IActionResult Create()
        {
            ViewBag.EscolaId = new SelectList(_context.Escolas.OrderBy(x => x.Nome), "Id", "Nome");
            return View();
        }

        [Authorize(AuthorizationConstants.Permissions.Alunos.Create)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Aluno aluno)
        {
            if (aluno.TurmaId == 0)
            {
                ModelState.AddModelError("", "Escola e/ou Sala e/ou Turma inválido(s)");

                ViewBag.EscolaId = new SelectList(_context.Escolas, "Id", "Nome");

                return View(aluno);
            }

            var turma = await _context.Turmas
                .AsNoTracking()
                .Include(x => x.Sala)
                .ThenInclude(x => x.Escola)
                .FirstOrDefaultAsync(x => x.Id == aluno.TurmaId);

            if (aluno.Cpf.Codigo == null || !aluno.Cpf.IsValid())
            {
                ModelState.AddModelError("", "CPF Inválido");

                ResetDataSelectValues(turma);

                return View(aluno);
            }

            if (!ModelState.IsValid)
            {
                if (ModelState.ContainsKey("Nascimento"))
                {
                    ModelState.AddModelError("", "Data de Nascimento Inválida");
                }
                else
                {
                    ModelState.AddModelError("", "Algum campo está inválido");
                }

                ResetDataSelectValues(turma);

                return View(aluno);
            }

            var result = await _userService.CriarContaDeAlunoAsync(aluno.Cpf.Normalize());

            if (!result.Succeeded)
            {
                ModelState.AddModelError("", "Email e/ou Senha Inválida(s)/Existente");

                ViewData["EscolaId"] = new SelectList(_context.Escolas.OrderBy(x => x.Nome), "Id", "Nome", turma.Sala.EscolaId);
                ViewData["SalaId"] = new SelectList(_context.Salas.Where(x => x.EscolaId == turma.Sala.EscolaId).OrderBy(x => x.Nome), "Id", "Nome", turma.SalaId);
                ViewData["TurmaId"] = new SelectList(_context.Turmas.Where(x => x.SalaId == turma.SalaId), "Id", "Nome", turma.Id);
                return View(aluno);
            }

            _context.Add(aluno);
            await _context.SaveChangesAsync();

            return RedirectToAction(nameof(Index));
        }

        [Authorize(AuthorizationConstants.Permissions.Alunos.Update)]
        public async Task<IActionResult> Edit(int id)
        {
            var aluno = await _context.Alunos
                .AsNoTracking()
                .Include(a => a.Cpf)
                .Include(a => a.Turma)
                .ThenInclude(x => x.Etapa)
                .Include(x => x.Turma)
                .ThenInclude(x => x.Sala)
                .ThenInclude(x => x.Escola)
                .FirstOrDefaultAsync(x => x.Id == id);

            if (aluno is null)
            {
                return NotFound();
            }

            var salasEscola = await _context.Salas
                .AsNoTracking()
                .Where(x => x.EscolaId == aluno.Turma.Sala.EscolaId)
                .ToListAsync();

            var turmasSala = await _context.Turmas
                .AsNoTracking()
                .Where(x => x.SalaId == aluno.Turma.SalaId)
                .ToListAsync();

            if (aluno is null)
            {
                return NotFound();
            }

            ViewBag.EscolaId = new SelectList(_context.Escolas.OrderBy(x => x.Nome), "Id", "Nome", aluno.Turma.Sala.EscolaId);
            ViewBag.SalaId = new SelectList(salasEscola, "Id", "Nome", aluno.Turma.SalaId);
            ViewBag.TurmaId = new SelectList(turmasSala, "Id", "Nome", aluno.TurmaId);

            return View(aluno);
        }

        [Authorize(AuthorizationConstants.Permissions.Alunos.Update)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, Aluno aluno)
        {
            if (id != aluno.Id)
            {
                return NotFound();
            }

            if (aluno.TurmaId == 0)
            {
                ModelState.AddModelError("", "Escola e/ou Sala e/ou Turma inválido(s)");

                ViewBag.EscolaId = new SelectList(_context.Escolas, "Id", "Nome");

                return View(aluno);
            }

            var turma = await _context.Turmas
                .AsNoTracking()
                .Include(x => x.Sala)
                .ThenInclude(x => x.Escola)
                .FirstOrDefaultAsync(x => x.Id == aluno.TurmaId);

            if (!ModelState.IsValid)
            {
                if (ModelState.ContainsKey("Nascimento"))
                {
                    ModelState.AddModelError("", "Data de Nascimento Inválida");
                }
                else
                {
                    ModelState.AddModelError("", "Algum campo está inválido");
                }

                ResetDataSelectValues(turma);

                return View(aluno);
            }

            if (aluno.Cpf.Codigo == null || !aluno.Cpf.IsValid())
            {
                ModelState.AddModelError("", "CPF Inválido");

                ResetDataSelectValues(turma);

                return View(aluno);
            }

            try
            {
                // AsNoTracking: o Update(aluno) abaixo anexa outra instância com o mesmo Id; com o
                // original rastreado, o EF Core lançava "another instance with the same key value".
                var alunoOriginal = await _context.Alunos
                    .AsNoTracking()
                    .FirstOrDefaultAsync(x => x.Id == aluno.Id);

                if (alunoOriginal is null)
                {
                    return NotFound();
                }

                if (aluno.Cpf.Normalize() != alunoOriginal.Cpf.Normalize())
                {
                    var result = await _userService.AtualizarContaDeAlunoAsync(aluno, alunoOriginal);
                    if (!result.Succeeded)
                    {
                        ModelState.AddModelError("", "Email e/ou Senha Inválida(s)/Existente");

                        ResetDataSelectValues(turma);

                        return View(aluno);
                    }
                }

                _context.Update(aluno);
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                if (!_context.Alunos.Any(e => e.Id == id))
                {
                    return NotFound();
                }

                throw;
            }

            return RedirectToAction(nameof(Index));
        }


        [Authorize(AuthorizationConstants.Permissions.Alunos.Delete)]
        public async Task<IActionResult> Delete(int id)
        {
            var aluno = await _context.Alunos
                .AsNoTracking()
                .Include(a => a.Cpf)
                .Include(a => a.Turma)
                .ThenInclude(x => x.Etapa)
                .Include(x => x.Turma)
                .ThenInclude(x => x.Sala)
                .ThenInclude(x => x.Escola)
                .FirstOrDefaultAsync(x => x.Id == id);

            if (aluno is null)
            {
                return NotFound();
            }

            return View(aluno);
        }

        [Authorize(AuthorizationConstants.Permissions.Alunos.Delete)]
        [HttpPost]
        [ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var aluno = await _context.Alunos.FindAsync(id);
            if (aluno is null)
            {
                return RedirectToAction(nameof(Index));
            }

            _context.Alunos.Remove(aluno);

            // A conta usa o CPF só com dígitos. Antes a busca era pelo CPF formatado, não achava
            // nada e DeleteAsync(null) estourava: remover aluno sempre dava erro 500.
            var cpf = aluno.Cpf?.Normalize();
            var user = string.IsNullOrEmpty(cpf) ? null : await _context.Users.FirstOrDefaultAsync(x => x.UserName == cpf);
            if (user is not null)
            {
                _context.Users.Remove(user);
            }

            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }

        private void ResetDataSelectValues(Turma turma)
        {
            ViewBag.EscolaId = new SelectList(_context.Escolas.OrderBy(x => x.Nome), "Id", "Nome", turma.Sala.EscolaId);
            ViewBag.SalaId = new SelectList(_context.Salas.Where(x => x.EscolaId == turma.Sala.EscolaId).OrderBy(x => x.Nome), "Id", "Nome", turma.SalaId);
            ViewBag.TurmaId = new SelectList(_context.Turmas.Where(x => x.SalaId == turma.SalaId), "Id", "Nome", turma.Id);
        }
    }
}