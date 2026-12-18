using SAED.Core.Constants;
using SAED.Web.Services.Exportacao;
using System.Collections.Generic;
using System.Linq;

namespace SAED.Web.Areas.Administrador.ViewModels.Relatorios
{
    // Converte os relatórios da tela para o formato neutro de exportação (CSV, XLSX, PDF).
    public static class ExportacaoDeRelatorios
    {
        public static TabelaExportavel ParaExportacao(this RelatorioViewModel relatorio, string avaliacao)
        {
            var informacoes = new List<string> { $"Avaliação: {avaliacao}", $"Total de questões: {relatorio.QtdTotalQuestoes}" };
            informacoes.AddRange(relatorio.Itens.Select(x => $"{x.Nome}: {x.QtdQuestoes} {(x.QtdQuestoes == 1 ? "questão" : "questões")}"));
            if (relatorio.MostrarQtdAlunos)
            {
                informacoes.Add($"Quantidade de alunos: {relatorio.QtdAlunos}");
            }
            informacoes.Add($"Taxa de corte: {ApplicationConstants.TaxaCorte}%");
            if (relatorio.EscopoRestrito)
            {
                informacoes.Add("Somente as escolas vinculadas ao usuário.");
            }

            return new TabelaExportavel
            {
                NomeArquivo = $"R{relatorio.Codigo}-{avaliacao}",
                Titulo = $"{relatorio.Codigo} - {relatorio.Titulo}",
                Informacoes = informacoes,
                Colunas = relatorio.ColunasIdentificacao.Concat(relatorio.ColunasTaxa).ToList(),
                ColunasDeTexto = relatorio.ColunasIdentificacao.Count,
                Secoes = relatorio.Secoes.Select(secao => new SecaoExportavel
                {
                    Titulo = secao.Titulo,
                    Linhas = secao.Linhas
                        .Select(linha => linha.Identificacao.Cast<object?>().Concat(linha.Taxas.Cast<object?>()).ToList())
                        .ToList(),
                }).ToList(),
            };
        }

        public static TabelaExportavel ParaExportacao(this EvolucaoViewModel evolucao)
        {
            var comGrupo = evolucao.Medida != MedidaRelatorio.Disciplina;
            var comVariacao = evolucao.Colunas.Count > 1;

            var colunas = new List<string>();
            if (comGrupo)
            {
                colunas.Add("Disciplina");
            }
            colunas.Add(evolucao.NomeMedida);
            colunas.AddRange(evolucao.Colunas.Select(x => $"{x.Codigo} ({x.QtdAlunos} {(x.QtdAlunos == 1 ? "aluno" : "alunos")})"));
            if (comVariacao)
            {
                colunas.Add("Variação (p.p.)");
            }

            var informacoes = new List<string>
            {
                $"Recorte: {evolucao.Recorte}",
                $"Taxa de corte: {ApplicationConstants.TaxaCorte}%",
            };
            if (comVariacao)
            {
                informacoes.Add("A variação compara a última avaliação com a primeira em que o item teve respostas.");
            }

            return new TabelaExportavel
            {
                NomeArquivo = $"Evolucao-{evolucao.NomeMedida}",
                Titulo = $"Evolução entre avaliações por {evolucao.NomeMedida.ToLowerInvariant()}",
                Informacoes = informacoes,
                Colunas = colunas,
                ColunasDeTexto = comGrupo ? 2 : 1,
                Secoes = evolucao.Linhas.Count == 0 ? new() : new()
                {
                    new SecaoExportavel
                    {
                        Linhas = evolucao.Linhas.Select(linha =>
                        {
                            var celulas = new List<object?>();
                            if (comGrupo)
                            {
                                celulas.Add(linha.Grupo);
                            }
                            celulas.Add(linha.Nome);
                            celulas.AddRange(linha.Taxas.Cast<object?>());
                            if (comVariacao)
                            {
                                celulas.Add(linha.Variacao is { } variacao ? new Pontos(variacao) : null);
                            }
                            return celulas;
                        }).ToList(),
                    },
                },
            };
        }
    }
}
