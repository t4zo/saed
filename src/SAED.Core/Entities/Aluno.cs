using SAED.Core.Interfaces;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace SAED.Core.Entities
{
    public class Aluno : IEntity, IEquatable<Aluno>
    {
        public int TurmaId { get; set; }
        public Turma Turma { get; set; } = null!;
        public string Nome { get; set; } = null!;
        public Cpf? Cpf { get; set; }
        // Renderiza <input type="date"> (valor yyyy-MM-dd), independente da cultura do servidor.
        [DataType(DataType.Date)]
        public DateOnly Nascimento { get; set; }
        public ICollection<RespostaAluno> RespostaAlunos { get; set; } = new List<RespostaAluno>();
        public int Id { get; set; }

        public bool Equals(Aluno? other)
        {
            if (ReferenceEquals(null, other)) return false;
            if (ReferenceEquals(this, other)) return true;
            return Id == other.Id;
        }

        public override bool Equals(object? obj)
        {
            if (ReferenceEquals(null, obj)) return false;
            if (ReferenceEquals(this, obj)) return true;
            if (obj.GetType() != GetType()) return false;
            return Equals((Aluno)obj);
        }

        public override int GetHashCode()
        {
            return Id;
        }
    }
}