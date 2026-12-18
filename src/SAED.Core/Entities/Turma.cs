using SAED.Core.Interfaces;
using System.Collections.Generic;

namespace SAED.Core.Entities
{
    public class Turma : IEntity
    {
        public int SalaId { get; set; }
        public Sala Sala { get; set; } = null!;
        public int EtapaId { get; set; }
        public Etapa Etapa { get; set; } = null!;
        public int TurnoId { get; set; }
        public Turno Turno { get; set; } = null!;
        public int FormaId { get; set; }
        public Forma Forma { get; set; } = null!;
        public string Nome { get; set; } = null!;
        public bool Extinta { get; set; }
        public ICollection<Aluno> Alunos { get; set; } = new List<Aluno>();
        public int Id { get; set; }

        public void ClearReferenceCycle()
        {
            Sala = null!;
            Etapa = null!;
            Turno = null!;
            Forma = null!;
        }
    }
}