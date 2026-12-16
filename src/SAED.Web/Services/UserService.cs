using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SAED.Core.Constants;
using SAED.Core.Entities;
using SAED.Persistence.Identity;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace SAED.Web.Services
{
    public class UserService
    {
        private readonly UserManager<ApplicationUser> _userManager;

        public UserService(UserManager<ApplicationUser> userManager)
        {
            _userManager = userManager;
        }

        // Conta do aluno: usuário e e-mail = CPF só com dígitos, grupo Aluno e nenhuma senha. O aluno
        // entra com o código de acesso que o aplicador gera (página /aluno), não com senha.
        public async Task<IdentityResult> CriarContaDeAlunoAsync(string cpf)
        {
            var user = new ApplicationUser { UserName = cpf, Email = cpf };
            var result = await _userManager.CreateAsync(user);

            if (result.Succeeded)
            {
                await _userManager.AddToRoleAsync(user, AuthorizationConstants.Roles.Aluno);
            }

            return result;
        }

        // Contas de aluno para a importação em lote, no mesmo formato de CriarContaDeAlunoAsync, mas
        // gravadas de uma vez por quem chama. A unicidade do CPF é conferida antes, na validação da planilha.
        public IReadOnlyList<ApplicationUser> NovasContasDeAluno(IReadOnlyList<string> cpfs)
        {
            return cpfs.Select(cpf => new ApplicationUser
            {
                UserName = cpf,
                NormalizedUserName = _userManager.NormalizeName(cpf),
                Email = cpf,
                NormalizedEmail = _userManager.NormalizeEmail(cpf),
                SecurityStamp = System.Guid.NewGuid().ToString("N").ToUpperInvariant(),
            }).ToArray();
        }

        // CPF corrigido no cadastro: a conta acompanha. Sem conta (cadastro antigo), nada a fazer:
        // ela é criada na primeira entrada com código.
        public async Task<IdentityResult> AtualizarContaDeAlunoAsync(Aluno novoAluno, Aluno alunoOriginal)
        {
            var user = await _userManager.Users.FirstOrDefaultAsync(x => x.UserName == alunoOriginal.Cpf.Normalize());
            if (user is null)
            {
                return IdentityResult.Success;
            }

            await _userManager.SetEmailAsync(user, novoAluno.Cpf.Normalize());
            return await _userManager.SetUserNameAsync(user, novoAluno.Cpf.Normalize());
        }

        public async Task<IEnumerable<IdentityError>> ValidatePasswordAsync(string password)
        {
            var passwordErrors = new List<IdentityError>();
            foreach (var passwordValidator in _userManager.PasswordValidators)
            {
                var validationResult = await passwordValidator.ValidateAsync(_userManager, null, password);
                if (!validationResult.Succeeded)
                {
                    passwordErrors = validationResult.Errors.ToList();
                }
            }

            return passwordErrors;
        }
    }
}