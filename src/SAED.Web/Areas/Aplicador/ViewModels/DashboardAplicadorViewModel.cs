using SAED.Core.Entities;
using System.Collections.Generic;

namespace SAED.Web.Areas.Aplicador.ViewModels
{
    public class DashboardAplicadorViewModel
    {
        public int EscolaId { get; set; }
        public Escola Escola { get; set; } = null!;
        public int EtapaId { get; set; }
        public Etapa Etapa { get; set; } = null!;
        public int TurmaId { get; set; }
        public Turma Turma { get; set; } = null!;
        public int AlunoId { get; set; }
        public Aluno Aluno { get; set; } = null!;
        public IList<Questao> Questoes { get; set; } = new List<Questao>();
        public RespostasViewModel RespostasViewModel { get; set; } = new();
    }
}