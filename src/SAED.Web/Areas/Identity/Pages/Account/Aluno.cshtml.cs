using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SAED.Core.Constants;
using SAED.Persistence.Data;
using SAED.Persistence.Identity;
using SAED.Web.Extensions;
using SAED.Web.Services;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using static SAED.Core.Constants.AuthorizationConstants;

namespace SAED.Web.Areas.Identity.Pages.Account
{
    // Entrada do aluno: CPF e o código de acesso que o aplicador entregou. Substitui o login com
    // o CPF como senha. A sessão fica presa ao aluno e à avaliação do código (SessaoDeAlunoFilter).
    [AllowAnonymous]
    public class AlunoModel : PageModel
    {
        private readonly ApplicationDbContext _context;
        private readonly CodigosDeAcesso _codigos;
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly ILogger<AlunoModel> _logger;

        public AlunoModel(ApplicationDbContext context, CodigosDeAcesso codigos, SignInManager<ApplicationUser> signInManager,
            UserManager<ApplicationUser> userManager, ILogger<AlunoModel> logger)
        {
            _context = context;
            _codigos = codigos;
            _signInManager = signInManager;
            _userManager = userManager;
            _logger = logger;
        }

        [BindProperty]
        public InputModel Input { get; set; } = new();
        public void OnGet()
        {
        }

        public async Task<IActionResult> OnPostAsync()
        {
            if (!ModelState.IsValid)
            {
                return Page();
            }

            var validacao = await _codigos.ValidarAsync(Input.Cpf, Input.Codigo);
            if (validacao.Situacao == CodigosDeAcesso.Situacao.Invalido)
            {
                _logger.LogWarning("Código de acesso recusado");
                ModelState.AddModelError(string.Empty, "CPF ou código incorreto, ou código vencido. Confira com o aplicador.");
                return Page();
            }

            if (validacao.Situacao == CodigosDeAcesso.Situacao.ProvaConcluida)
            {
                ModelState.AddModelError(string.Empty, "Esta prova já foi concluída.");
                return Page();
            }

            var cpf = new string(Input.Cpf.Where(char.IsDigit).ToArray());
            var user = await _userManager.FindByNameAsync(cpf);
            if (user is null)
            {
                // Aluno cadastrado sem conta (cadastro antigo): cria a conta, sem senha.
                user = new ApplicationUser { UserName = cpf, Email = cpf };
                var criada = await _userManager.CreateAsync(user);
                if (!criada.Succeeded)
                {
                    ModelState.AddModelError(string.Empty, "Não foi possível entrar. Procure o aplicador.");
                    return Page();
                }
                await _userManager.AddToRoleAsync(user, Roles.Aluno);
            }

            await _signInManager.SignInWithClaimsAsync(user, isPersistent: false, new[]
            {
                new Claim(CustomClaimTypes.AlunoDaSessao, validacao.AlunoId.ToString(CultureInfo.InvariantCulture)),
                new Claim(CustomClaimTypes.AvaliacaoDaSessao, validacao.AvaliacaoId.ToString(CultureInfo.InvariantCulture)),
            });

            var avaliacao = await _context.Avaliacoes.AsNoTracking().FirstAsync(x => x.Id == validacao.AvaliacaoId);
            HttpContext.Session.Clear();
            HttpContext.Session.Set(SessionConstants.Avaliacao, avaliacao);

            _logger.LogInformation("Aluno {AlunoId} entrou com código de acesso na avaliação {AvaliacaoId}", validacao.AlunoId, validacao.AvaliacaoId);
            return LocalRedirect($"/aplicador/selecao/{validacao.AlunoId}");
        }

        public class InputModel
        {
            [Required(ErrorMessage = "Informe o CPF.")]
            public string Cpf { get; set; } = string.Empty;
            [Required(ErrorMessage = "Informe o código de acesso.")]
            public string Codigo { get; set; } = string.Empty;
        }
    }
}
