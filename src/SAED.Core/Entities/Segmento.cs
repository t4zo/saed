using SAED.Core.Interfaces;
using System.Collections.Generic;

namespace SAED.Core.Entities
{
    public class Segmento : IEntity
    {
        public string Nome { get; set; } = null!;
        public string Sigla { get; set; } = null!;
        public int CursoId { get; set; }
        public Curso Curso { get; set; } = null!;
        public ICollection<Etapa> Etapas { get; set; } = new List<Etapa>();
        public int Id { get; set; }
    }
}