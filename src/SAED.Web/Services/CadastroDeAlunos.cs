using Microsoft.EntityFrameworkCore;
using SAED.Core.Entities;
using SAED.Persistence.Data;
using System.Threading.Tasks;

namespace SAED.Web.Services
{
    // Regras do cadastro de um aluno, fora do controller: a turma tem de existir e estar no
    // escopo do usuário, o CPF tem de ser válido, e o CPF é também o login da conta do aluno,
    // que é criada ou renomeada junto.
    public class CadastroDeAlunos
    {
        public enum Situacao
        {
            Salvo,
            CpfInvalido,
            ContaRecusada,
            NaoEncontrado,
        }

        private readonly ApplicationDbContext _context;
        private readonly EscopoEscolas _escopo;
        private readonly UserService _userService;

        public CadastroDeAlunos(ApplicationDbContext context, EscopoEscolas escopo, UserService userService)
        {
            _context = context;
            _escopo = escopo;
            _userService = userService;
        }

        // null: turma inexistente (id adulterado no formulário) ou de escola fora do escopo.
        public async Task<Turma?> TurmaPermitidaAsync(int turmaId)
        {
            if (!await _escopo.PermiteTurmaAsync(turmaId))
            {
                return null;
            }

            return await _context.Turmas
                .AsNoTracking()
                .Include(x => x.Sala)
                .ThenInclude(x => x.Escola)
                .FirstOrDefaultAsync(x => x.Id == turmaId);
        }

        // A turma vem de TurmaPermitidaAsync: só assim o aluno entra numa turma permitida.
        public async Task<Situacao> CriarAsync(Aluno aluno, Turma turma)
        {
            if (aluno.Cpf is null || !aluno.Cpf.IsValid())
            {
                return Situacao.CpfInvalido;
            }

            var conta = await _userService.CriarContaDeAlunoAsync(aluno.Cpf.Normalize());
            if (!conta.Succeeded)
            {
                return Situacao.ContaRecusada;
            }

            aluno.TurmaId = turma.Id;
            _context.Add(aluno);
            await _context.SaveChangesAsync();
            return Situacao.Salvo;
        }

        public async Task<Situacao> AtualizarAsync(Aluno aluno, Turma turma)
        {
            if (!await _escopo.PermiteAlunoAsync(aluno.Id))
            {
                return Situacao.NaoEncontrado;
            }

            if (aluno.Cpf is null || !aluno.Cpf.IsValid())
            {
                return Situacao.CpfInvalido;
            }

            // AsNoTracking: o Update(aluno) abaixo anexa outra instância com o mesmo Id; com o
            // original rastreado, o EF Core lançava "another instance with the same key value".
            var original = await _context.Alunos.AsNoTracking().FirstOrDefaultAsync(x => x.Id == aluno.Id);
            if (original is null)
            {
                return Situacao.NaoEncontrado;
            }

            if (aluno.Cpf.Normalize() != original.Cpf?.Normalize())
            {
                var conta = await _userService.AtualizarContaDeAlunoAsync(aluno, original);
                if (!conta.Succeeded)
                {
                    return Situacao.ContaRecusada;
                }
            }

            aluno.TurmaId = turma.Id;
            _context.Update(aluno);
            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                // Apagado por outra pessoa entre a abertura do formulário e o envio.
                if (!await _context.Alunos.AnyAsync(x => x.Id == aluno.Id))
                {
                    return Situacao.NaoEncontrado;
                }

                throw;
            }

            return Situacao.Salvo;
        }
    }
}
