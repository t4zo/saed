using Microsoft.AspNetCore.Mvc.Rendering;
using System;
using System.Collections.Generic;

namespace SAED.Web.Areas.Aplicador.ViewModels
{
    // Tela em que o aplicador escolhe a turma e gera os códigos de acesso dos alunos.
    public class CodigosAcessoViewModel
    {
        public static readonly int[] ValidadesEmHoras = { 2, 4, 8, 24 };

        public string Avaliacao { get; set; } = string.Empty;
        public int? EscolaId { get; set; }
        public int? EtapaId { get; set; }
        public int? TurmaId { get; set; }
        public int Horas { get; set; } = 4;

        public List<SelectListItem> Escolas { get; set; } = new();
        public List<SelectListItem> Etapas { get; set; } = new();
        public List<SelectListItem> Turmas { get; set; } = new();

        public string? Turma { get; set; }
        public List<AlunoCodigo> Alunos { get; set; } = new();

        // Preenchido só logo depois de gerar: os códigos não ficam guardados em claro.
        public List<CodigoImpresso> Gerados { get; set; } = new();
        public string Endereco { get; set; } = string.Empty;
    }

    public record AlunoCodigo(int Id, string Nome, bool Concluida, DateTime? ValidoAte, bool Bloqueado);

    public record CodigoImpresso(string Nome, string Codigo, DateTime ValidoAte);
}
