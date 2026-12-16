using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SAED.Core.Entities;
using SAED.Persistence.Data;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;

namespace SAED.Web.Services
{
    // Códigos com que o aluno entra para fazer a prova (substituem o login com CPF como senha).
    //
    // - O aplicador gera um código por aluno para a avaliação, com validade de algumas horas.
    // - O código tem 6 caracteres de um alfabeto sem 0/O, 1/I/L (~887 milhões de combinações) e
    //   só o hash fica no banco. Depois de MaximoTentativas erros do mesmo aluno, ele deixa de valer.
    // - Concluir a prova apaga o código.
    public class CodigosDeAcesso
    {
        public const int Tamanho = 6;
        private const string Alfabeto = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";

        private readonly ApplicationDbContext _context;
        private readonly PasswordHasher<CodigoAcesso> _hasher = new();

        // Hash de um código qualquer: conferido quando o CPF não existe ou não tem código, para que
        // o tempo de resposta não revele quais CPFs são de alunos.
        private static readonly Lazy<string> HashFalso = new(() => new PasswordHasher<CodigoAcesso>().HashPassword(null!, NovoCodigo()));

        public CodigosDeAcesso(ApplicationDbContext context)
        {
            _context = context;
        }

        public record CodigoGerado(int AlunoId, string Codigo, DateTime ValidoAte);

        public enum Situacao
        {
            Valido,
            Invalido,
            ProvaConcluida,
        }

        public record Validacao(Situacao Situacao, int AlunoId = 0, int AvaliacaoId = 0);

        // Gera (ou troca) o código de cada aluno para a avaliação. Devolve os códigos em claro, que
        // não ficam guardados em lugar nenhum.
        public async Task<List<CodigoGerado>> GerarAsync(int avaliacaoId, IReadOnlyCollection<int> alunoIds, TimeSpan validade)
        {
            var validoAte = DateTime.UtcNow.Add(validade);
            var novos = alunoIds.Distinct().Select(alunoId => new CodigoGerado(alunoId, NovoCodigo(), validoAte)).ToList();

            var entidades = novos.Select(x => new CodigoAcesso
            {
                AvaliacaoId = avaliacaoId,
                AlunoId = x.AlunoId,
                ValidoAte = validoAte,
            }).ToArray();

            // O hash (PBKDF2) é a parte cara; para uma turma inteira, em paralelo.
            System.Threading.Tasks.Parallel.For(0, entidades.Length, i => entidades[i].CodigoHash = _hasher.HashPassword(entidades[i], novos[i].Codigo));

            var ids = novos.Select(x => x.AlunoId).ToList();
            var antigos = await _context.CodigosAcesso
                .Where(x => x.AvaliacaoId == avaliacaoId && ids.Contains(x.AlunoId))
                .ToListAsync();

            await using var transacao = await _context.Database.BeginTransactionAsync();
            _context.CodigosAcesso.RemoveRange(antigos);
            await _context.SaveChangesAsync();
            _context.CodigosAcesso.AddRange(entidades);
            await _context.SaveChangesAsync();
            await transacao.CommitAsync();

            return novos;
        }

        // Confere CPF e código. A resposta não diz qual dos dois estava errado.
        public async Task<Validacao> ValidarAsync(string cpf, string codigo)
        {
            var digitos = new string((cpf ?? "").Where(char.IsDigit).ToArray());
            var normalizado = Normalizar(codigo);
            if (digitos.Length != 11 || normalizado.Length != Tamanho)
            {
                return new Validacao(Situacao.Invalido);
            }

            var formatado = $"{digitos[..3]}.{digitos[3..6]}.{digitos[6..9]}-{digitos[9..]}";
            var alunoId = await _context.Alunos
                .Where(x => x.Cpf!.Codigo == formatado || x.Cpf.Codigo == digitos)
                .Select(x => (int?)x.Id)
                .FirstOrDefaultAsync();
            if (alunoId is null)
            {
                _hasher.VerifyHashedPassword(null!, HashFalso.Value, normalizado);
                return new Validacao(Situacao.Invalido);
            }

            var agora = DateTime.UtcNow;
            var ativos = await _context.CodigosAcesso
                .Where(x => x.AlunoId == alunoId && x.ValidoAte > agora && x.Tentativas < CodigoAcesso.MaximoTentativas)
                .ToListAsync();

            if (ativos.Count == 0)
            {
                _hasher.VerifyHashedPassword(null!, HashFalso.Value, normalizado);
                return new Validacao(Situacao.Invalido);
            }

            var certo = ativos.FirstOrDefault(x => _hasher.VerifyHashedPassword(x, x.CodigoHash, normalizado) != PasswordVerificationResult.Failed);
            if (certo is null)
            {
                foreach (var ativo in ativos)
                {
                    ativo.Tentativas++;
                }
                await _context.SaveChangesAsync();
                return new Validacao(Situacao.Invalido);
            }

            var concluida = await _context.RespostaAlunos.AnyAsync(x => x.AvaliacaoId == certo.AvaliacaoId && x.AlunoId == alunoId);
            return new Validacao(concluida ? Situacao.ProvaConcluida : Situacao.Valido, alunoId.Value, certo.AvaliacaoId);
        }

        // Prova concluída: o código não serve mais.
        public async Task RemoverAsync(int avaliacaoId, int alunoId)
        {
            await _context.CodigosAcesso
                .Where(x => x.AvaliacaoId == avaliacaoId && x.AlunoId == alunoId)
                .ExecuteDeleteAsync();
        }

        public static string Normalizar(string codigo) =>
            new string((codigo ?? "").ToUpperInvariant().Where(c => Alfabeto.Contains(c)).ToArray());

        public static string NovoCodigo() => RandomNumberGenerator.GetString(Alfabeto, Tamanho);
    }
}
