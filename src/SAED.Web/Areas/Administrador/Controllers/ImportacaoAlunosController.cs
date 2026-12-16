using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SAED.Core.Constants;
using SAED.Persistence.Data;
using SAED.Web.Areas.Administrador.ViewModels;
using SAED.Web.Filters;
using SAED.Web.Services;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace SAED.Web.Areas.Administrador.Controllers
{
    // Cadastro de alunos em lote: envia a planilha, confere a prévia e confirma.
    [Area(AuthorizationConstants.Areas.Administrador)]
    [AuditoriaDadosPessoais]
    [Authorize(AuthorizationConstants.Permissions.Alunos.Create)]
    public class ImportacaoAlunosController : Controller
    {
        private const long TamanhoMaximo = 1024 * 1024;

        private readonly ApplicationDbContext _context;
        private readonly ImportadorAlunos _importador;
        private readonly UserService _userService;
        private readonly ILogger<ImportacaoAlunosController> _logger;

        public ImportacaoAlunosController(ApplicationDbContext context, ImportadorAlunos importador, UserService userService,
            ILogger<ImportacaoAlunosController> logger)
        {
            _context = context;
            _importador = importador;
            _userService = userService;
            _logger = logger;
        }

        public IActionResult Index() => View(new ImportacaoAlunosViewModel());

        public IActionResult Modelo() =>
            File(Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(ImportadorAlunos.Modelo())).ToArray(),
                "text/csv; charset=utf-8", "modelo-importacao-alunos.csv");

        [HttpPost]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(TamanhoMaximo + 64 * 1024)]
        public async Task<IActionResult> Index(IFormFile arquivo)
        {
            if (arquivo is null || arquivo.Length == 0)
            {
                ModelState.AddModelError(string.Empty, "Escolha o arquivo CSV.");
                return View(new ImportacaoAlunosViewModel());
            }

            if (arquivo.Length > TamanhoMaximo)
            {
                ModelState.AddModelError(string.Empty, "O arquivo passa de 1 MB. Divida a planilha.");
                return View(new ImportacaoAlunosViewModel());
            }

            await using var stream = arquivo.OpenReadStream();
            var resultado = await _importador.LerAsync(stream);

            return View(Previa(resultado));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Confirmar(string dados)
        {
            List<ImportadorAlunos.Linha> linhas;
            try
            {
                linhas = JsonSerializer.Deserialize<List<ImportadorAlunos.Linha>>(dados ?? "[]") ?? new();
            }
            catch (JsonException)
            {
                return BadRequest();
            }

            var recebido = new ImportadorAlunos.Resultado();
            recebido.Linhas.AddRange(linhas.Take(ImportadorAlunos.MaximoLinhas));

            // O banco pode ter mudado desde a prévia (outra importação, cadastro manual): valida de novo
            // e, se algo deixou de valer, mostra a prévia outra vez sem gravar nada.
            var resultado = await _importador.ValidarAsync(recebido);
            if (!resultado.PodeImportar || resultado.Linhas.Any(x => !x.Valida))
            {
                ModelState.AddModelError(string.Empty, "Os dados mudaram desde a prévia. Confira as linhas abaixo e envie de novo.");
                return View(nameof(Index), Previa(resultado));
            }

            // Tudo ou nada, numa transação: contas de acesso (como no cadastro manual: usuário e
            // senha iguais ao CPF, grupo Aluno) e alunos. Antes era uma conta por vez pelo
            // UserManager, e 1000 alunos levavam uns dois minutos.
            var alunos = resultado.Linhas.Select(ImportadorAlunos.ParaAluno).ToList();
            var contas = _userService.NovasContasDeAluno(alunos.Select(x => x.Cpf.Normalize()).ToList());
            var grupoAluno = await _context.Roles.Where(x => x.Name == AuthorizationConstants.Roles.Aluno).Select(x => x.Id).SingleAsync();

            await using var transacao = await _context.Database.BeginTransactionAsync();
            try
            {
                _context.Users.AddRange(contas);
                await _context.SaveChangesAsync();
                _context.UserRoles.AddRange(contas.Select(x => new IdentityUserRole<int> { UserId = x.Id, RoleId = grupoAluno }));
                _context.Alunos.AddRange(alunos);
                await _context.SaveChangesAsync();
                await transacao.CommitAsync();
            }
            catch (DbUpdateException ex)
            {
                // Outro cadastro com o mesmo CPF entrou entre a validação e a gravação.
                await transacao.RollbackAsync();
                _context.ChangeTracker.Clear();
                _logger.LogWarning(ex, "Importação de alunos cancelada");
                ModelState.AddModelError(string.Empty, "Os dados mudaram desde a prévia. Confira as linhas abaixo e envie de novo. Nenhum aluno foi importado.");
                return View(nameof(Index), Previa(await _importador.ValidarAsync(recebido)));
            }

            _logger.LogInformation("{Quantidade} alunos importados por planilha", resultado.Linhas.Count);
            TempData["Mensagem"] = $"{resultado.Linhas.Count} alunos importados.";
            return RedirectToAction(nameof(Index), "Alunos");
        }

        private static ImportacaoAlunosViewModel Previa(ImportadorAlunos.Resultado resultado) => new()
        {
            Resultado = resultado,
            Dados = JsonSerializer.Serialize(resultado.Validas.ToList()),
        };
    }
}
