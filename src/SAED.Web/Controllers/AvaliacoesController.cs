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
                // A avaliação vai no endereço: outra aba pode ficar em outra avaliação.
                return RedirectToAction("Index", "Dashboard", new { area = AuthorizationConstants.Areas.Administrador, avaliacaoId = avaliacao.Id });
            }

            if (User.IsInRole(Roles.Aplicador))
            {
                return Redirect($"{AuthorizationConstants.Areas.Aplicador}/Selecao".ToLowerInvariant());
            }

            // O aluno não passa por aqui: entra em /aluno com o código, que já define a avaliação.
            return RedirectToAction(nameof(Index));
        }
    }
}