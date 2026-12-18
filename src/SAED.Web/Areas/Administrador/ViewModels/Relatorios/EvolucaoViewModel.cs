using Microsoft.AspNetCore.Mvc.Rendering;
using System.Collections.Generic;

namespace SAED.Web.Areas.Administrador.ViewModels.Relatorios
{
    // Evolução da taxa de acerto entre avaliações: uma coluna por avaliação, uma linha por
    // disciplina, tema ou descritor, e a variação entre a primeira e a última avaliação.
    public class EvolucaoViewModel
    {
        // Filtros (query string do formulário).
        public List<int> AvaliacaoIds { get; set; } = new();
        public MedidaRelatorio Medida { get; set; } = MedidaRelatorio.Disciplina;
        public int? EscolaId { get; set; }
        public int? TurmaId { get; set; }
        public int? AlunoId { get; set; }

        // Opções dos filtros.
        public List<SelectListItem> Avaliacoes { get; set; } = new();
        public List<SelectListItem> Escolas { get; set; } = new();
        public List<SelectListItem> Turmas { get; set; } = new();
        public List<SelectListItem> Alunos { get; set; } = new();

        // Verdadeiro quando o usuário só vê as escolas a que está vinculado.
        public bool EscopoRestrito { get; set; }

        // Resultado.
        public string NomeMedida { get; set; } = string.Empty;
        public string Recorte { get; set; } = string.Empty;
        public List<ColunaEvolucao> Colunas { get; set; } = new();
        public List<LinhaEvolucao> Linhas { get; set; } = new();
    }

    public record ColunaEvolucao(int AvaliacaoId, string Codigo, int QtdAlunos);

    public class LinhaEvolucao
    {
        // Disciplina do tema ou descritor; nulo quando a medida é a própria disciplina.
        public string? Grupo { get; set; }
        public string Nome { get; set; } = string.Empty;
        // Taxa de acerto (0 a 100) em cada avaliação; nulo quando não houve respostas.
        public List<double?> Taxas { get; set; } = new();

        // Diferença, em pontos percentuais, entre a última e a primeira taxa conhecidas; nula
        // quando o item só tem resultado em uma avaliação.
        public double? Variacao { get; set; }
    }
}
