using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SAED.Core.Constants;
using SAED.Core.Extensions;
using SAED.Persistence.Data;
using SAED.Persistence.Identity;
using SAED.Web.Areas.Administrador.ViewModels;
using SAED.Web.Services;
using SAED.Core.Entities;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using static SAED.Core.Constants.AuthorizationConstants;

namespace SAED.Web.Areas.Administrador.Controllers
{
    [Area(AuthorizationConstants.Areas.Administrador)]
    public class UsuariosController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly UserService _userService;

        public UsuariosController(ApplicationDbContext context, UserManager<ApplicationUser> userManager, UserService userService)
        {
            _context = context;
            _userManager = userManager;
            _userService = userService;
        }

        [Authorize(Permissions.Usuarios.View)]
        public async Task<IActionResult> Index()
        {
            if (_context.Users is null)
            {
                return View();
            }

            return View(await _context.Users.ToListAsync());
        }

        [Authorize(Permissions.Usuarios.Create)]
        public async Task<IActionResult> Create()
        {
            ViewBag.AllRoles = _context.Roles.Select(x => x.Name).OrderBy(role => role).ToList();
            ViewBag.AllPermissions = typeof(Permissions).GetAllPublicConstantValues<string>().OrderBy(permission => permission).ToList();
            ViewBag.Escolas = await EscolasAsync();

            return View();
        }

        [Authorize(Permissions.Usuarios.Create)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(UsuarioViewModel viewModel)
        {
            var errors = (await _userService.ValidatePasswordAsync(viewModel.Password)).ToList();
            if (errors.Count == 0)
            {
                var user = new ApplicationUser { UserName = viewModel.Usuario.UserName, Email = viewModel.Usuario.Email };
                var result = await _userManager.CreateAsync(user, viewModel.Password ?? string.Empty);
                if (result.Succeeded)
                {
                    return await ConcluirCriacaoAsync(user, viewModel);
                }

                errors.AddRange(result.Errors);
            }

            // Volta ao formulário com o motivo (senha fraca, e-mail repetido...) e o que já foi preenchido.
            foreach (var error in errors)
            {
                ModelState.AddModelError(string.Empty, error.Description);
            }

            ViewBag.AllRoles = _context.Roles.Select(x => x.Name).OrderBy(role => role).ToList();
            ViewBag.AllPermissions = typeof(Permissions).GetAllPublicConstantValues<string>().OrderBy(permission => permission).ToList();
            ViewBag.Escolas = await EscolasAsync();
            return View(viewModel);
        }

        private async Task<IActionResult> ConcluirCriacaoAsync(ApplicationUser user, UsuarioViewModel viewModel)
        {
            if (viewModel.RolesEscolhidas is not null)
            {
                await _userManager.AddToRolesAsync(user, viewModel.RolesEscolhidas);
            }

            if (viewModel.PermissoesEscolhidas is not null)
            {
                var claims = viewModel.PermissoesEscolhidas
                    .Select(x => new Claim(CustomClaimTypes.Permission, x))
                    .ToList();

                await _userManager.AddClaimsAsync(user, claims);
            }

            await GravarEscolasAsync(user.Id, viewModel.EscolasEscolhidas);

            return RedirectToAction(nameof(Index));
        }

        [Authorize(Permissions.Usuarios.Update)]
        public async Task<IActionResult> Edit(int id)
        {
            var user = await _context.Users.FirstOrDefaultAsync(x => x.Id == id);

            if (user is null)
            {
                return NotFound();
            }

            var userRoles = _context.UserRoles.Where(x => x.UserId == user.Id);
            var roles = _context.Roles
                .Where(role => userRoles.Select(userRole => userRole.RoleId).Contains(role.Id) && role.Name != null)
                .Select(x => x.Name!)
                .OrderBy(role => role)
                .ToList();

            ViewBag.AllRoles = _context.Roles
                .Where(role => role.Name != null && !roles.Contains(role.Name))
                .Select(role => role.Name!)
                .OrderBy(role => role)
                .ToList();

            var userPermissions = _context.UserClaims
                .Where(x => x.UserId == user.Id)
                .Select(x => x.ClaimValue);

            var permissions = typeof(Permissions).GetAllPublicConstantValues<string>()
                .Where(permission => userPermissions.Contains(permission))
                .OrderBy(permission => permission)
                .ToList();

            ViewBag.AllPermissions = typeof(Permissions).GetAllPublicConstantValues<string>()
                .Where(permission => !permissions.Contains(permission))
                .OrderBy(permission => permission)
                .ToList();

            ViewBag.Escolas = await EscolasAsync();
            var escolas = await _context.UsuariosEscolas
                .Where(x => x.UserId == user.Id)
                .Select(x => x.EscolaId.ToString(CultureInfo.InvariantCulture))
                .ToListAsync();

            return View(new UsuarioViewModel
            {
                Usuario = user, RolesEscolhidas = roles, PermissoesEscolhidas = permissions, EscolasEscolhidas = escolas
            });
        }

        [Authorize(Permissions.Usuarios.Update)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, UsuarioViewModel viewModel)
        {
            if (!ModelState.IsValid)
            {
                return View();
            }

            if (viewModel.Password is not null)
            {
                var errors = await _userService.ValidatePasswordAsync(viewModel.Password);

                if (errors.Any())
                {
                    return RedirectToAction(nameof(Edit));
                }
            }

            var user = await _context.Users.FirstOrDefaultAsync(x => x.Id == viewModel.Usuario.Id);
            if (user is null)
            {
                return NotFound();
            }

            if (user.Email != viewModel.Usuario.Email)
            {
                await _userManager.SetEmailAsync(user, viewModel.Usuario.Email);
            }

            if (user.UserName != viewModel.Usuario.UserName)
            {
                await _userManager.SetUserNameAsync(user, viewModel.Usuario.UserName);
            }

            if (viewModel.Password is not null)
            {
                user.PasswordHash = _userManager.PasswordHasher.HashPassword(user, viewModel.Password);
            }

            await _userManager.UpdateAsync(user);

            var userRoles = await _userManager.GetRolesAsync(user);
            await _userManager.RemoveFromRolesAsync(user, userRoles);

            var userClaims = await _userManager.GetClaimsAsync(user);
            await _userManager.RemoveClaimsAsync(user, userClaims);

            if (viewModel.RolesEscolhidas is not null)
            {
                await _userManager.AddToRolesAsync(user, viewModel.RolesEscolhidas);
            }

            if (viewModel.PermissoesEscolhidas is not null)
            {
                var claims = viewModel.PermissoesEscolhidas
                    .Select(x => new Claim(CustomClaimTypes.Permission, x))
                    .ToList();

                await _userManager.AddClaimsAsync(user, claims);
            }

            await GravarEscolasAsync(user.Id, viewModel.EscolasEscolhidas);

            return RedirectToAction(nameof(Index));
        }

        // Id → nome das escolas, para a lista dupla (envia o id, mostra o nome).
        private async Task<Dictionary<string, string>> EscolasAsync()
        {
            return await _context.Escolas
                .AsNoTracking()
                .ToDictionaryAsync(x => x.Id.ToString(CultureInfo.InvariantCulture), x => x.Nome);
        }

        // Troca os vínculos do usuário pelas escolas escolhidas (ids que não existem são ignorados).
        private async Task GravarEscolasAsync(int userId, IList<string> escolhidas)
        {
            var ids = (escolhidas ?? new List<string>())
                .Select(x => int.TryParse(x, out var id) ? id : 0)
                .ToHashSet();
            var validas = await _context.Escolas.Where(x => ids.Contains(x.Id)).Select(x => x.Id).ToListAsync();

            var atuais = await _context.UsuariosEscolas.Where(x => x.UserId == userId).ToListAsync();
            _context.UsuariosEscolas.RemoveRange(atuais.Where(x => !validas.Contains(x.EscolaId)));
            _context.UsuariosEscolas.AddRange(validas
                .Where(id => atuais.All(x => x.EscolaId != id))
                .Select(id => new UsuarioEscola { UserId = userId, EscolaId = id }));

            await _context.SaveChangesAsync();
        }

        [Authorize(Permissions.Usuarios.Delete)]
        [HttpPost]
        [ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(string id)
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user is null)
            {
                return RedirectToAction(nameof(Index));
            }

            await _userManager.DeleteAsync(user);
            return RedirectToAction(nameof(Index));
        }
    }
}