using System.Globalization;
using SAED.Core.Entities;
using SAED.Web.Areas.Administrador.ViewModels.Relatorios;
using System;
using System.Collections.Generic;
using System.Linq;

namespace SAED.Web.Areas.Administrador.Controllers
{
    // Monta qualquer um dos relatórios R100 a R305 a partir das respostas da avaliação.
    //
    // Taxa de acerto = respostas corretas ÷ respostas dadas, sempre dentro do mesmo recorte
    // (município, etapa, distrito, escola ou aluno, e a disciplina, tema ou descritor da coluna).
    // Linhas e seções só aparecem para recortes que têm respostas.
    public static class MontadorRelatorio
    {
        public static RelatorioViewModel Montar(string codigo, string titulo, MedidaRelatorio medida,
            AgrupamentoRelatorio agrupamento, IReadOnlyList<RespostaAluno> respostas)
        {
            var contador = new ContadorRespostas(respostas);
            var itens = ItensDaMedida(medida, respostas);
            var medidaNasColunas = medida == MedidaRelatorio.Disciplina && agrupamento != AgrupamentoRelatorio.Municipio;

            var relatorio = new RelatorioViewModel
            {
                Codigo = codigo,
                Titulo = titulo,
                NomeMedida = NomeDaMedida(medida),
                QtdTotalQuestoes = contador.Questoes(),
                QtdAlunos = contador.Alunos(),
                MostrarQtdAlunos = agrupamento == AgrupamentoRelatorio.Municipio,
                Itens = itens.Select(item => new ItemMedida(item.Nome, Contar(contador.Questoes, Grupo.Todos, medida, item.Id))).ToList(),
            };

            relatorio.ColunasIdentificacao.AddRange(RotulosDoGrupo(agrupamento));
            if (medidaNasColunas)
            {
                if (agrupamento != AgrupamentoRelatorio.EscolaAluno)
                {
                    relatorio.ColunasIdentificacao.Add("Alunos");
                }
                relatorio.ColunasTaxa.AddRange(itens.Select(x => x.Nome));
            }
            else
            {
                relatorio.ColunasIdentificacao.Add(relatorio.NomeMedida);
                relatorio.ColunasTaxa.Add("Taxa de Acerto");
            }

            var grupos = respostas
                .Select(x => Grupo.De(x.Aluno, agrupamento))
                .Distinct()
                .ToList();

            var secoes = grupos
                .GroupBy(x => (x.SecaoId, x.SecaoNome))
                .OrderBy(x => x.Key.SecaoNome, StringComparer.CurrentCulture);

            foreach (var secaoGrupos in secoes)
            {
                var secao = new SecaoRelatorio { Titulo = secaoGrupos.Key.SecaoNome };

                foreach (var grupo in secaoGrupos.OrderBy(x => x.Ordem).ThenBy(x => x.Rotulos.LastOrDefault(), StringComparer.CurrentCulture))
                {
                    if (medidaNasColunas)
                    {
                        var linha = new LinhaRelatorio { Identificacao = grupo.Rotulos.ToList() };
                        if (agrupamento != AgrupamentoRelatorio.EscolaAluno)
                        {
                            linha.Identificacao.Add(contador.Alunos(etapaId: grupo.EtapaId, distritoId: grupo.DistritoId,
                                escolaId: grupo.EscolaId).ToString(CultureInfo.InvariantCulture));
                        }
                        linha.Taxas.AddRange(itens.Select(item => Taxa(contador, grupo, medida, item.Id)));
                        secao.Linhas.Add(linha);
                    }
                    else
                    {
                        foreach (var item in itens)
                        {
                            var taxa = Taxa(contador, grupo, medida, item.Id);
                            if (taxa is null)
                            {
                                continue;
                            }

                            secao.Linhas.Add(new LinhaRelatorio
                            {
                                Identificacao = grupo.Rotulos.Append(item.Nome).ToList(),
                                Taxas = { taxa },
                            });
                        }
                    }
                }

                relatorio.Secoes.Add(secao);
            }

            return relatorio;
        }

        private static double? Taxa(ContadorRespostas contador, Grupo grupo, MedidaRelatorio medida, int itemId)
        {
            var respostas = Contar(contador.Respostas, grupo, medida, itemId);
            if (respostas == 0)
            {
                return null;
            }

            var corretas = Contar(contador.Corretas, grupo, medida, itemId);
            return Math.Round(100.0 * corretas / respostas, 1);
        }

        private delegate int Contagem(int? alunoId, int? etapaId, int? distritoId, int? escolaId,
            int? disciplinaId, int? temaId, int? descritorId);

        private static int Contar(Contagem contagem, Grupo grupo, MedidaRelatorio medida, int itemId)
        {
            return contagem(grupo.AlunoId, grupo.EtapaId, grupo.DistritoId, grupo.EscolaId,
                medida == MedidaRelatorio.Disciplina ? itemId : null,
                medida == MedidaRelatorio.Tema ? itemId : null,
                medida == MedidaRelatorio.Descritor ? itemId : null);
        }

        private static List<(int Id, string Nome)> ItensDaMedida(MedidaRelatorio medida, IReadOnlyList<RespostaAluno> respostas)
        {
            var descritores = respostas.Select(x => x.Alternativa.Questao.Descritor);
            return medida switch
            {
                MedidaRelatorio.Disciplina => descritores.Select(x => x.Tema.Disciplina)
                    .DistinctBy(x => x.Id).OrderBy(x => x.Id)
                    .Select(x => (x.Id, x.Nome)).ToList(),
                MedidaRelatorio.Tema => descritores.Select(x => x.Tema)
                    .DistinctBy(x => x.Id).OrderBy(x => x.DisciplinaId).ThenBy(x => x.Id)
                    .Select(x => (x.Id, x.Nome)).ToList(),
                _ => descritores
                    .DistinctBy(x => x.Id).OrderBy(x => x.Tema.DisciplinaId).ThenBy(x => x.TemaId).ThenBy(x => x.Id)
                    .Select(x => (x.Id, x.Nome)).ToList(),
            };
        }

        private static string NomeDaMedida(MedidaRelatorio medida) => medida switch
        {
            MedidaRelatorio.Disciplina => "Disciplina",
            MedidaRelatorio.Tema => "Tema",
            _ => "Descritor",
        };

        private static string[] RotulosDoGrupo(AgrupamentoRelatorio agrupamento) => agrupamento switch
        {
            AgrupamentoRelatorio.Municipio => Array.Empty<string>(),
            AgrupamentoRelatorio.Distrito => new[] { "Distrito" },
            AgrupamentoRelatorio.Escola => new[] { "Escola" },
            AgrupamentoRelatorio.EscolaAluno => new[] { "Etapa", "Aluno" },
            _ => new[] { "Etapa" },
        };

        // Recorte de uma linha: os ids filtram as contagens; seção e rótulos vão para a tela.
        private sealed record Grupo(int? DistritoId, int? EscolaId, int? EtapaId, int? AlunoId,
            int SecaoId, string? SecaoNome, int Ordem, string[] Rotulos)
        {
            public static readonly Grupo Todos = new(null, null, null, null, 0, null, 0, Array.Empty<string>());

            public static Grupo De(Aluno aluno, AgrupamentoRelatorio agrupamento)
            {
                var turma = aluno.Turma;
                var escola = turma.Sala.Escola;
                var distrito = escola.Distrito;
                var etapa = turma.Etapa;

                return agrupamento switch
                {
                    AgrupamentoRelatorio.Etapa => new(null, null, etapa.Id, null, 0, null, etapa.Id, new[] { etapa.Nome }),
                    AgrupamentoRelatorio.Distrito => new(distrito.Id, null, null, null, 0, null, 0, new[] { distrito.Nome }),
                    AgrupamentoRelatorio.DistritoEtapa => new(distrito.Id, null, etapa.Id, null, distrito.Id, distrito.Nome, etapa.Id, new[] { etapa.Nome }),
                    AgrupamentoRelatorio.Escola => new(null, escola.Id, null, null, 0, null, 0, new[] { escola.Nome }),
                    AgrupamentoRelatorio.EscolaEtapa => new(null, escola.Id, etapa.Id, null, escola.Id, escola.Nome, etapa.Id, new[] { etapa.Nome }),
                    AgrupamentoRelatorio.EscolaAluno => new(null, escola.Id, null, aluno.Id, escola.Id, escola.Nome, etapa.Id, new[] { etapa.Nome, aluno.Nome }),
                    _ => Todos,
                };
            }

            // Igualdade pelos ids (os rótulos são derivados deles).
            public bool Equals(Grupo? other) => other is not null && DistritoId == other.DistritoId
                && EscolaId == other.EscolaId && EtapaId == other.EtapaId && AlunoId == other.AlunoId;

            public override int GetHashCode() => HashCode.Combine(DistritoId, EscolaId, EtapaId, AlunoId);
        }
    }
}
