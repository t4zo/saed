using Microsoft.EntityFrameworkCore;
using SAED.Core.Entities;
using SAED.Persistence.Data;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace SAED.Web.Services
{
    // Importação de alunos por planilha (CSV). Cada linha diz a turma por escola + etapa + turma
    // (a sala só desempata quando há duas turmas com o mesmo nome na mesma escola e etapa).
    // Nada é gravado aqui: a tela mostra a prévia e o controller grava as linhas válidas.
    public class ImportadorAlunos
    {
        public const int MaximoLinhas = 1000;
        public static readonly string[] Colunas = { "escola", "etapa", "turma", "sala", "nome", "nascimento", "cpf" };
        private static readonly string[] Obrigatorias = { "escola", "etapa", "turma", "nome", "nascimento", "cpf" };
        private static readonly string[] FormatosData = { "dd/MM/yyyy", "d/M/yyyy", "yyyy-MM-dd" };

        private readonly ApplicationDbContext _context;

        static ImportadorAlunos()
        {
            // Windows-1252: o Excel em português salva "CSV (separado por vírgulas)" nessa codificação.
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        }

        public ImportadorAlunos(ApplicationDbContext context)
        {
            _context = context;
        }

        public record Linha(int Numero, string Escola, string Etapa, string Turma, string Sala, string Nome, string Nascimento, string Cpf)
        {
            public int TurmaId { get; init; }
            public string? TurmaDescricao { get; init; }
            public List<string> Erros { get; } = new();
            public bool Valida => Erros.Count == 0;
        }

        public class Resultado
        {
            public List<Linha> Linhas { get; } = new();
            public List<string> Erros { get; } = new();
            public IEnumerable<Linha> Validas => Linhas.Where(x => x.Valida);
            public bool PodeImportar => Erros.Count == 0 && Validas.Any();
        }

        public async Task<Resultado> LerAsync(Stream arquivo)
        {
            var resultado = new Resultado();
            string texto;
            using (var memoria = new MemoryStream())
            {
                await arquivo.CopyToAsync(memoria);
                texto = Decodificar(memoria.ToArray());
            }

            var registros = Csv.Ler(texto).Where(campos => campos.Any(c => !string.IsNullOrWhiteSpace(c))).ToList();
            if (registros.Count == 0)
            {
                resultado.Erros.Add("O arquivo está vazio.");
                return resultado;
            }

            var cabecalho = registros[0].Select(Normalizar).ToList();
            var faltando = Obrigatorias.Where(c => !cabecalho.Contains(c)).ToList();
            if (faltando.Count > 0)
            {
                resultado.Erros.Add($"Faltam colunas no cabeçalho: {string.Join(", ", faltando)}. Use o modelo da página.");
                return resultado;
            }

            if (registros.Count - 1 > MaximoLinhas)
            {
                resultado.Erros.Add($"O arquivo tem {registros.Count - 1} alunos; o limite é {MaximoLinhas} por importação. Divida a planilha.");
                return resultado;
            }

            string Campo(IReadOnlyList<string> campos, string coluna)
            {
                var indice = cabecalho.IndexOf(coluna);
                return indice >= 0 && indice < campos.Count ? campos[indice].Trim() : string.Empty;
            }

            for (var i = 1; i < registros.Count; i++)
            {
                var campos = registros[i];
                resultado.Linhas.Add(new Linha(i + 1, Campo(campos, "escola"), Campo(campos, "etapa"), Campo(campos, "turma"),
                    Campo(campos, "sala"), Campo(campos, "nome"), Campo(campos, "nascimento"), Campo(campos, "cpf")));
            }

            return await ValidarAsync(resultado);
        }

        // Também usado na confirmação: o banco pode ter mudado entre a prévia e o envio.
        public async Task<Resultado> ValidarAsync(Resultado resultado)
        {
            var turmas = await _context.Turmas
                .AsNoTracking()
                .Select(t => new { t.Id, t.Nome, t.Extinta, Sala = t.Sala.Nome, Escola = t.Sala.Escola.Nome, Etapa = t.Etapa.Nome })
                .ToListAsync();

            var cpfsCadastrados = (await _context.Alunos.AsNoTracking().Select(a => a.Cpf!.Codigo).ToListAsync())
                .Where(c => c != null)
                .Select(SoDigitos)
                .ToHashSet();
            // Conta de acesso que sobrou de um aluno removido à mão, por exemplo: o CPF não pode virar usuário de novo.
            var cpfsDoArquivo = resultado.Linhas.Select(x => SoDigitos(x.Cpf)).Where(x => x.Length > 0).Distinct().ToList();
            var contasExistentes = (await _context.Users.AsNoTracking()
                    .Where(u => u.UserName != null && cpfsDoArquivo.Contains(u.UserName))
                    .Select(u => u.UserName!)
                    .ToListAsync())
                .ToHashSet();
            var cpfsNoArquivo = new HashSet<string>();

            var validadas = new Resultado();
            validadas.Erros.AddRange(resultado.Erros);

            foreach (var linha in resultado.Linhas)
            {
                var erros = new List<string>();

                if (string.IsNullOrWhiteSpace(linha.Nome))
                {
                    erros.Add("Nome em branco.");
                }
                else if (linha.Nome.Length > 256)
                {
                    erros.Add("Nome com mais de 256 caracteres.");
                }

                if (!DateOnly.TryParseExact(linha.Nascimento, FormatosData, CultureInfo.InvariantCulture, DateTimeStyles.None, out var nascimento))
                {
                    erros.Add("Nascimento inválido (use dd/mm/aaaa).");
                }
                else if (nascimento > DateOnly.FromDateTime(DateTime.Today) || nascimento.Year < 1900)
                {
                    erros.Add("Nascimento fora do intervalo esperado.");
                }

                var cpf = SoDigitos(linha.Cpf);
                if (!Cpf.IsValid(cpf))
                {
                    erros.Add("CPF inválido.");
                }
                else if (cpfsCadastrados.Contains(cpf))
                {
                    erros.Add("CPF já cadastrado.");
                }
                else if (contasExistentes.Contains(cpf))
                {
                    erros.Add("Já existe um usuário com este CPF.");
                }
                else if (!cpfsNoArquivo.Add(cpf))
                {
                    erros.Add("CPF repetido no arquivo.");
                }

                var candidatas = turmas
                    .Where(t => Igual(t.Escola, linha.Escola) && Igual(t.Etapa, linha.Etapa) && Igual(t.Nome, linha.Turma))
                    .ToList();
                if (candidatas.Count > 1 && !string.IsNullOrWhiteSpace(linha.Sala))
                {
                    candidatas = candidatas.Where(t => Igual(t.Sala, linha.Sala)).ToList();
                }

                var turmaId = 0;
                string? turmaDescricao = null;
                if (candidatas.Count == 0)
                {
                    erros.Add("Turma não encontrada (confira escola, etapa e turma; cadastre a turma antes).");
                }
                else if (candidatas.Count > 1)
                {
                    erros.Add("Há mais de uma turma com esse nome: preencha a coluna sala.");
                }
                else if (candidatas[0].Extinta)
                {
                    erros.Add("A turma está extinta.");
                }
                else
                {
                    turmaId = candidatas[0].Id;
                    turmaDescricao = $"{candidatas[0].Escola} · {candidatas[0].Etapa} · {candidatas[0].Nome} (sala {candidatas[0].Sala})";
                }

                // Linha nova (não "with"): a lista de erros não é compartilhada com a original.
                var validada = new Linha(linha.Numero, linha.Escola, linha.Etapa, linha.Turma, linha.Sala, linha.Nome, linha.Nascimento, linha.Cpf)
                {
                    TurmaId = turmaId,
                    TurmaDescricao = turmaDescricao,
                };
                validada.Erros.AddRange(erros);
                validadas.Linhas.Add(validada);
            }

            return validadas;
        }

        public static Aluno ParaAluno(Linha linha)
        {
            var digitos = SoDigitos(linha.Cpf);
            return new Aluno
            {
                TurmaId = linha.TurmaId,
                Nome = linha.Nome.Trim(),
                Nascimento = DateOnly.ParseExact(linha.Nascimento, FormatosData, CultureInfo.InvariantCulture),
                Cpf = new Cpf($"{digitos[..3]}.{digitos[3..6]}.{digitos[6..9]}-{digitos[9..]}"),
            };
        }

        public static string Modelo() =>
            "escola;etapa;turma;sala;nome;nascimento;cpf\r\n" +
            "Nome da escola;5º Ano;Turma A;;Nome do aluno;15/03/2015;529.982.247-25\r\n";

        private static string Decodificar(byte[] bytes)
        {
            try
            {
                // UTF-8 estrito (com ou sem BOM); se não for, é Windows-1252.
                return new UTF8Encoding(false, true).GetString(bytes).TrimStart('﻿');
            }
            catch (DecoderFallbackException)
            {
                return Encoding.GetEncoding(1252).GetString(bytes);
            }
        }

        private static string SoDigitos(string? valor) => new((valor ?? string.Empty).Where(char.IsAsciiDigit).ToArray());

        // Compara nomes sem diferenciar maiúsculas, acentos e espaços repetidos ("5º ANO" = "5º Ano").
        private static bool Igual(string? a, string? b) => Normalizar(a) == Normalizar(b);

        private static string Normalizar(string? valor)
        {
            var semAcento = new string((valor ?? string.Empty).Normalize(NormalizationForm.FormD)
                .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                .ToArray());
            return string.Join(' ', semAcento.ToLowerInvariant().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        }

        // Leitor de CSV (RFC 4180): aspas, aspas duplicadas e quebras de linha dentro de aspas.
        // O separador é o que aparece no cabeçalho: ";" (Excel em português) ou ",".
        public static class Csv
        {
            public static IEnumerable<List<string>> Ler(string texto)
            {
                var primeiraLinha = texto.Split('\n')[0];
                var separador = primeiraLinha.Count(c => c == ';') >= primeiraLinha.Count(c => c == ',') ? ';' : ',';

                var campos = new List<string>();
                var campo = new StringBuilder();
                var entreAspas = false;

                for (var i = 0; i < texto.Length; i++)
                {
                    var c = texto[i];
                    if (entreAspas)
                    {
                        if (c == '"' && i + 1 < texto.Length && texto[i + 1] == '"')
                        {
                            campo.Append('"');
                            i++;
                        }
                        else if (c == '"')
                        {
                            entreAspas = false;
                        }
                        else
                        {
                            campo.Append(c);
                        }
                    }
                    else if (c == '"')
                    {
                        entreAspas = true;
                    }
                    else if (c == separador)
                    {
                        campos.Add(campo.ToString());
                        campo.Clear();
                    }
                    else if (c == '\n' || c == '\r')
                    {
                        if (c == '\r' && i + 1 < texto.Length && texto[i + 1] == '\n')
                        {
                            i++;
                        }

                        campos.Add(campo.ToString());
                        campo.Clear();
                        yield return campos;
                        campos = new List<string>();
                    }
                    else
                    {
                        campo.Append(c);
                    }
                }

                if (campo.Length > 0 || campos.Count > 0)
                {
                    campos.Add(campo.ToString());
                    yield return campos;
                }
            }
        }
    }
}
