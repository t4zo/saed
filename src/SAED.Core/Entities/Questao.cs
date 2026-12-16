using SAED.Core.Interfaces;
using System;
using System.Collections.Generic;

namespace SAED.Core.Entities
{
    public class Questao : IEntity, IEquatable<Questao>
    {
        public int DescritorId { get; set; }
        public Descritor Descritor { get; set; } = null!;
        public int EtapaId { get; set; }
        public Etapa Etapa { get; set; } = null!;
        public string Item { get; set; } = null!;
        public string? Descricao { get; set; }
        public string Enunciado { get; set; } = null!;
        public bool Habilitada { get; set; }
        public IList<Avaliacao> Avaliacoes { get; set; } = new List<Avaliacao>();
        public IList<Alternativa> Alternativas { get; set; } = new List<Alternativa>();
        public int Id { get; set; }

        public bool Equals(Questao? other)
        {
            if (ReferenceEquals(null, other)) return false;
            if (ReferenceEquals(this, other)) return true;
            return Id == other.Id;
        }


        public void ClearReferenceCycle()
        {
            Descritor.Questoes = null!;
            Descritor.Tema.Descritores = null!;
            Descritor.Tema.Disciplina.Temas = null!;
        }

        public override bool Equals(object? obj)
        {
            if (ReferenceEquals(null, obj)) return false;
            if (ReferenceEquals(this, obj)) return true;
            if (obj.GetType() != GetType()) return false;
            return Equals((Questao)obj);
        }

        public override int GetHashCode()
        {
            return Id;
        }
    }
}