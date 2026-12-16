using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using SAED.Core.Entities;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace SAED.Persistence.Data
{
    // Monta os registros da tela de auditoria a partir do ChangeTracker. Captura antes de salvar
    // (valores antigos) e gera depois (chaves criadas pelo banco já preenchidas).
    internal static class Auditor
    {
        private const int TamanhoMaximoValor = 200;

        // Dados de aplicação de prova e infraestrutura: volume alto e nenhuma decisão de usuário.
        private static readonly HashSet<Type> Ignorados = new()
        {
            typeof(RegistroAuditoria),
            typeof(RespostaEmAndamento),
            typeof(RespostaAluno),
            typeof(DataProtectionKey),
            typeof(IdentityUserToken<int>),
            typeof(IdentityUserLogin<int>),
        };

        // Segredos e campos técnicos que mudam sozinhos (carimbos, contadores de login).
        private static readonly HashSet<string> CamposIgnorados = new()
        {
            "CreatedBy", "CreatedDate", "UpdatedBy", "UpdatedDate",
            "PasswordHash", "CodigoHash", "SecurityStamp", "ConcurrencyStamp", "NormalizedEmail", "NormalizedUserName", "NormalizedName",
            "AccessFailedCount", "LockoutEnd",
        };

        private static readonly Regex PareceCpf = new(@"^\d{3}\.?\d{3}\.?\d{3}-?\d{2}$", RegexOptions.Compiled);

        internal sealed record Campo(string Nome, string? Antes, string? Depois);

        internal sealed class Pendente
        {
            public required EntityEntry Entrada { get; init; }
            public required string Acao { get; init; }
            public required string Entidade { get; init; }
            // Nula até o INSERT de uma criação.
            public string? Chave { get; set; }
            public required List<Campo> Campos { get; init; }
        }

        // Entidade alterada com Update() sem ter sido carregada (o caso das telas de edição) chega com
        // valor original = valor atual: o "antes" vem do banco, numa consulta pela chave.
        public static async Task<List<Pendente>> CapturarAsync(ChangeTracker changeTracker, CancellationToken cancellationToken)
        {
            // Chave: a própria entidade. Entries() devolve EntityEntry novos a cada chamada.
            var doBanco = new Dictionary<object, PropertyValues?>(ReferenceEqualityComparer.Instance);
            foreach (var entrada in changeTracker.Entries().Where(e => e.State == EntityState.Modified && !Ignorados.Contains(e.Metadata.ClrType)).ToList())
            {
                doBanco[entrada.Entity] = await entrada.GetDatabaseValuesAsync(cancellationToken);
            }

            return Capturar(changeTracker, doBanco);
        }

        public static List<Pendente> Capturar(ChangeTracker changeTracker)
        {
            var doBanco = changeTracker.Entries()
                .Where(e => e.State == EntityState.Modified && !Ignorados.Contains(e.Metadata.ClrType))
                .ToList()
                .ToDictionary(e => e.Entity, e => e.GetDatabaseValues(), ReferenceEqualityComparer.Instance);
            return Capturar(changeTracker, doBanco);
        }

        private static List<Pendente> Capturar(ChangeTracker changeTracker, Dictionary<object, PropertyValues?> doBanco)
        {
            var pendentes = new List<Pendente>();
            foreach (var entrada in changeTracker.Entries().ToList())
            {
                if (entrada.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted)
                    || Ignorados.Contains(entrada.Metadata.ClrType))
                {
                    continue;
                }

                var acao = entrada.State switch
                {
                    EntityState.Added => RegistroAuditoria.Criacao,
                    EntityState.Deleted => RegistroAuditoria.Remocao,
                    _ => RegistroAuditoria.Alteracao,
                };

                // Tipo "owned" (ex.: o CPF do aluno) aparece como alteração do dono.
                var ownership = entrada.Metadata.FindOwnership();
                var entidade = Nome(ownership?.PrincipalEntityType.ClrType ?? entrada.Metadata.ClrType);
                var prefixo = ownership is null ? string.Empty : ownership.PrincipalToDependent?.Name + ".";
                if (ownership is not null)
                {
                    acao = RegistroAuditoria.Alteracao;
                }

                var chaves = entrada.Metadata.FindPrimaryKey()?.Properties.Select(p => p.Name).ToHashSet() ?? new HashSet<string>();
                var campos = new List<Campo>();
                foreach (var propriedade in entrada.Properties)
                {
                    var nome = propriedade.Metadata.Name;
                    if (CamposIgnorados.Contains(nome) || (chaves.Contains(nome) && ownership is not null))
                    {
                        continue;
                    }

                    switch (entrada.State)
                    {
                        case EntityState.Added when !chaves.Contains(nome):
                            if (propriedade.CurrentValue is not null)
                            {
                                campos.Add(new Campo(prefixo + nome, null, Formatar(propriedade.CurrentValue)));
                            }
                            break;
                        case EntityState.Deleted:
                            campos.Add(new Campo(prefixo + nome, Formatar(propriedade.OriginalValue), null));
                            break;
                        case EntityState.Modified when propriedade.IsModified:
                            var antes = doBanco.TryGetValue(entrada.Entity, out var valores) && valores is not null
                                ? valores[propriedade.Metadata]
                                : propriedade.OriginalValue;
                            if (!Equals(antes, propriedade.CurrentValue))
                            {
                                campos.Add(new Campo(prefixo + nome, Formatar(antes), Formatar(propriedade.CurrentValue)));
                            }
                            break;
                    }
                }

                if (acao == RegistroAuditoria.Alteracao && campos.Count == 0)
                {
                    continue;
                }

                pendentes.Add(new Pendente
                {
                    Entrada = entrada,
                    Acao = acao,
                    Entidade = entidade,
                    Chave = entrada.State == EntityState.Added ? null : Chave(entrada),
                    Campos = campos,
                });
            }

            return pendentes;
        }

        public static IEnumerable<RegistroAuditoria> Gerar(IEnumerable<Pendente> pendentes, string usuario, DateTime data)
        {
            // Criação: a chave só existe depois do INSERT.
            foreach (var pendente in pendentes)
            {
                pendente.Chave ??= Chave(pendente.Entrada);
            }

            // O dono e seus tipos "owned" (aluno e CPF) viram um registro só.
            return pendentes
                .GroupBy(p => (p.Entidade, p.Chave))
                .Select(grupo => new RegistroAuditoria
                {
                    Data = data,
                    Usuario = usuario,
                    Acao = grupo.Select(p => p.Acao).FirstOrDefault(a => a != RegistroAuditoria.Alteracao) ?? RegistroAuditoria.Alteracao,
                    Entidade = grupo.Key.Entidade,
                    Chave = grupo.Key.Chave,
                    Alteracoes = JsonSerializer.Serialize(grupo.SelectMany(p => p.Campos).ToList()),
                })
                .ToList();
        }

        private static string Chave(EntityEntry entrada) =>
            string.Join(",", entrada.Metadata.FindPrimaryKey()?.Properties.Select(p => Convert.ToString(entrada.Property(p.Name).CurrentValue, CultureInfo.InvariantCulture))
                             ?? Enumerable.Empty<string>());

        // "IdentityUserRole`1" -> "IdentityUserRole".
        private static string Nome(Type tipo) => tipo.Name.Split('`')[0];

        private static string? Formatar(object? valor)
        {
            var texto = valor switch
            {
                null => null,
                DateTime data => data.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
                DateOnly data => data.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                IFormattable formatavel => formatavel.ToString(null, CultureInfo.InvariantCulture),
                _ => valor.ToString(),
            };

            if (texto is null)
            {
                return null;
            }

            // CPF (inclusive como login de aluno) fica mascarado, como nas listagens.
            if (PareceCpf.IsMatch(texto))
            {
                var digitos = new string(texto.Where(char.IsAsciiDigit).ToArray());
                return $"***.{digitos.Substring(3, 3)}.{digitos.Substring(6, 3)}-**";
            }

            return texto.Length > TamanhoMaximoValor ? texto[..(TamanhoMaximoValor - 1)] + "…" : texto;
        }
    }
}
