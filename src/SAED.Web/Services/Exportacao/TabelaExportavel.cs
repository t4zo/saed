using System.Collections.Generic;

namespace SAED.Web.Services.Exportacao
{
    // Formato neutro dos relatórios para exportação: um título, linhas de informação
    // (quantidade de questões, taxa de corte...) e uma ou mais tabelas com o mesmo cabeçalho.
    public class TabelaExportavel
    {
        public string NomeArquivo { get; set; } = string.Empty;
        public string Titulo { get; set; } = string.Empty;
        public List<string> Informacoes { get; set; } = new();
        public List<string> Colunas { get; set; } = new();

        // Quantas das primeiras colunas são texto; as demais são taxas (0 a 100) ou números.
        public int ColunasDeTexto { get; set; }

        public List<SecaoExportavel> Secoes { get; set; } = new();
    }

    public class SecaoExportavel
    {
        // Nulo quando o relatório tem uma tabela só.
        public string? Titulo { get; set; }

        // Cada célula é string (colunas de texto), double? (taxa; nulo = sem respostas)
        // ou Pontos (diferença em pontos percentuais).
        public List<List<object?>> Linhas { get; set; } = new();
    }

    public readonly record struct Pontos(double Valor);
}
