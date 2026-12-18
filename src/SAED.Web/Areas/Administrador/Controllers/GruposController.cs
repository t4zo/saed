using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SAED.Core.Constants;
using SAED.Core.Extensions;
using SAED.Persistence.Data;
using SAED.Persistence.Identity;
using SAED.Web.Areas.Administrador.ViewModels;
using SAED.Web.Extensions;
using System;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using static SAED.Core.Constants.AuthorizationConstants;

namespace SAED.Web.Areas.Administrador.Controllers
{
    [Area(AuthorizationConstants.Areas.Administrador)]
    public class GruposController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly RoleManager<ApplicationRole> _roleManager;

        public GruposController(ApplicationDbContext context, RoleManager<ApplicationRole> roleManager)
        {
            _context = context;
            _roleManager = roleManager;
        }

        [Authorize(Permissions.Grupos.View)]
        public IActionResult Index()
        {
            ViewBag.Roles = _roleManager.Roles?.ToList();

            return View();
        }

        [Authorize(Permissions.Grupos.Create)]
        public IActionResult Create()
        {
            ViewBag.AllPermissions = typeof(Permissions).GetAllPublicConstantValues<string>().OrderBy(permission => permission);

            return View();
        }

        [Authorize(Permissions.Grupos.Create)]
        [HttpPost]
        public async Task<IActionResult> Create(GrupoViewModel viewModel)
        {
            var result = await _roleManager.CreateAsync(new ApplicationRole { Name = viewModel.Nome });
            if (!result.Succeeded)
            {
                // Volta ao formulário com o motivo (nome repetido, por exemplo) e o que já foi escolhido.
                foreach (var error in result.Errors)
                {
                    ModelState.AddModelError(string.Empty, error.Description);
                }

                ViewBag.AllPermissions = typeof(Permissions).GetAllPublicConstantValues<string>().OrderBy(permission => permission);
                return View(viewModel);
            }

            var role = await _roleManager.FindByNameAsync(viewModel.Nome)
                ?? throw new InvalidOperationException($"Grupo {viewModel.Nome} não encontrado depois de criado.");

            if (viewModel.PermissoesEscolhidas is not null)
            {
                foreach (var permissaoEscolhida in viewModel.PermissoesEscolhidas)
                {
                    await _roleManager.AddClaimAsync(role, new Claim(CustomClaimTypes.Permission, permissaoEscolhida));
                }
            }

            await _context.SaveChangesAsync();

            return RedirectToAction(nameof(Index));
        }

        [Authorize(Permissions.Grupos.Update)]
        public async Task<IActionResult> Edit(int id)
        {
            var role = await _context.Roles.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
            if (role is null)
            {
                return NotFound();
            }

            HttpContext.Session.Set(SessionConstants.Role, role.Name);
            ViewBag.Role = role;

            var roleClaims = await _context.RoleClaims
                .AsNoTracking()
                .Where(x => x.RoleId == role.Id && x.ClaimValue != null)
                .Select(x => x.ClaimValue!)
                .ToListAsync();

            ViewBag.AllPermissions = typeof(Permissions).GetAllPublicConstantValues<string>()
                .Where(permission => !roleClaims.Contains(permission)).OrderBy(permission => permission).ToList();

            return View(new GrupoViewModel { Nome = role.Name ?? string.Empty, PermissoesEscolhidas = roleClaims });
        }

        [Authorize(Permissions.Grupos.Update)]
        [HttpPost]
        public async Task<IActionResult> Edit(GrupoViewModel viewModel)
        {
            // O grupo em edição fica na sessão desde o GET; se ela expirou, recomeça pela lista.
            var roleName = HttpContext.Session.Get<string>(SessionConstants.Role);
            var role = roleName is null ? null : await _roleManager.FindByNameAsync(roleName);
            if (role is null)
            {
                return RedirectToAction(nameof(Index));
            }
            //var role = await _roleManager.FindByIdAsync(Role.Id.ToString());
            //_context.Entry(role).State = EntityState.Detached;
            role.Name = viewModel.Nome;

            var claims = await _roleManager.GetClaimsAsync(role);

            foreach (var claim in claims)
            {
                await _roleManager.RemoveClaimAsync(role, claim);
            }

            if (viewModel.PermissoesEscolhidas is not null)
            {
                foreach (var permissaoEscolhida in viewModel.PermissoesEscolhidas)
                {
                    await _roleManager.AddClaimAsync(role, new Claim(CustomClaimTypes.Permission, permissaoEscolhida));
                }
            }

            await _context.SaveChangesAsync();

            return RedirectToAction(nameof(Index));
        }

        [Authorize(Permissions.Grupos.Delete)]
        [HttpPost]
        [ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(string id)
        {
            var role = await _roleManager.FindByIdAsync(id);

            if (role is null)
            {
                return NotFound();
            }

            await _roleManager.DeleteAsync(role);

            return RedirectToAction(nameof(Index));
        }
    }
}