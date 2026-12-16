using System.Collections.Generic;

namespace SAED.Web.Areas.Administrador.ViewModels.Relatorios
{
    // O que é medido: a taxa de acerto por disciplina (1xx), tema (2xx) ou descritor (3xx).
    public enum MedidaRelatorio
    {
        Disciplina,
        Tema,
        Descritor,
    }

    // Como os resultados são agrupados. Os dois últimos níveis viram seções (uma tabela por
    // distrito ou escola) com uma linha por etapa ou por aluno.
    public enum AgrupamentoRelatorio
    {
        Municipio,
        Etapa,
        Distrito,
        DistritoEtapa,
        Escola,
        EscolaEtapa,
        EscolaAluno,
    }

    // Modelo único dos relatórios R100 a R305 (view Relatorio.cshtml).
    public class RelatorioViewModel
    {
        public string Codigo { get; set; } = string.Empty;
        public string Titulo { get; set; } = string.Empty;
        public string NomeMedida { get; set; } = string.Empty;
        public int QtdTotalQuestoes { get; set; }
        public int QtdAlunos { get; set; }

        // Mostra "Quantidade de Alunos" no topo (relatórios do município).
        public bool MostrarQtdAlunos { get; set; }

        // Verdadeiro quando o usuário só vê as escolas a que está vinculado.
        public bool EscopoRestrito { get; set; }

        // Itens da medida (disciplinas, temas ou descritores) com a quantidade de questões de cada um.
        public List<ItemMedida> Itens { get; set; } = new();

        // Cabeçalho das tabelas: colunas de identificação da linha seguidas das colunas de taxa.
        public List<string> ColunasIdentificacao { get; set; } = new();
        public List<string> ColunasTaxa { get; set; } = new();

        public List<SecaoRelatorio> Secoes { get; set; } = new();
    }

    public record ItemMedida(string Nome, int QtdQuestoes);

    public class SecaoRelatorio
    {
        // Nulo quando o relatório tem uma tabela só.
        public string? Titulo { get; set; }
        public List<LinhaRelatorio> Linhas { get; set; } = new();
    }

    public class LinhaRelatorio
    {
        public List<string> Identificacao { get; set; } = new();

        // Taxa de acerto (0 a 100) de cada coluna de taxa; nulo quando não há respostas.
        public List<double?> Taxas { get; set; } = new();
    }
}
