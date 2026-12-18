using SAED.Core.Interfaces;
using System.Collections.Generic;

namespace SAED.Core.Entities
{
    public class Turno : IEntity
    {
        public string Nome { get; set; } = null!;
        public ICollection<Turma> Turmas { get; set; } = new List<Turma>();
        public int Id { get; set; }
    }
}