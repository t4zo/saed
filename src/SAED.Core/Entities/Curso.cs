using SAED.Core.Interfaces;
using System.Collections.Generic;

namespace SAED.Core.Entities
{
    public class Curso : IEntity
    {
        public string Nome { get; set; } = null!;
        public string Sigla { get; set; } = null!;
        public ICollection<Segmento> Segmentos { get; set; } = new List<Segmento>();
        public int Id { get; set; }
    }
}