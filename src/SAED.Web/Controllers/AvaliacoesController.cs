using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using SAED.Core.Constants;
using SAED.Persistence.Data;
using SAED.Persistence.Extensions;
using SAED.Web.Extensions;
using System.Linq;
using System.Threading.Tasks;
using static SAED.Core.Constants.AuthorizationConstants;

namespace SAED.Web.Controllers
{
    [Authorize]
    public class AvaliacoesController : Controller
    {
        private readonly ApplicationDbContext _context;

        public AvaliacoesController(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Index()
        {
            var avaliacoes = await _context.Avaliacoes.AsNoTracking().ToListAsync();

            var userId = User.GetUserId();
            var user = await _context.Users.FirstOrDefaultAsync(x => x.Id == userId);

            // O aluno entra com o CPF sem pontuação como usuário: as avaliações que ele já
            // respondeu não aparecem de novo. Antes, todas as respostas de todas as avaliações
            // eram carregadas a cada acesso para fazer esse filtro em memória.
            var respondidas = await _context.RespostaAlunos
                .AsNoTracking()
                .Where(x => x.Aluno.Cpf.Codigo.Replace(".", "").Replace("-", "") == user.Email)
                .Select(x => x.AvaliacaoId)
                .Distinct()
                .ToListAsync();

            avaliacoes = avaliacoes.Where(x => !respondidas.Contains(x.Id)).ToList();

            ViewBag.Avaliacoes = new SelectList(avaliacoes, "Id", "Codigo");
            return View();
        }

        [HttpPost]
        public async Task<IActionResult> Index(int id)
        {
            var avaliacao = await _context.Avaliacoes.FindAsync(id);

            if (avaliacao is null)
            {
                return RedirectToAction(nameof(Index));
            }

            HttpContext.Session.Set(SessionConstants.Avaliacao, avaliacao);

            if (User.IsInRole(Roles.Superuser) || User.IsInRole(Roles.Administrador) || User.IsInRole(Roles.Diretor))
            {
                return Redirect($"{AuthorizationConstants.Areas.Administrador}/Dashboard".ToLower());
            }

            if (User.IsInRole(Roles.Aplicador))
            {
                return Redirect($"{AuthorizationConstants.Areas.Aplicador}/Selecao".ToLower());
            }

            if (User.IsInRole(Roles.Aluno))
            {
                var alunos = await _context.Alunos
                    .AsNoTracking()
                    .ToListAsync();

                var cpfAluno = User.Identity?.Name;

                var aluno = alunos.FirstOrDefault(x => x.Cpf.Normalize() == cpfAluno);
                return Redirect($"{AuthorizationConstants.Areas.Aplicador}/Selecao/{aluno?.Id}".ToLower());
            }

            return RedirectToAction(nameof(Index));
        }
    }
}