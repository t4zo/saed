using SAED.Core.Interfaces;
using System.Collections.Generic;

namespace SAED.Core.Entities
{
    public class Alternativa : IEntity
    {
        public string Descricao { get; set; } = null!;
        public bool Correta { get; set; }
        public int QuestaoId { get; set; }
        public Questao Questao { get; set; } = null!;
        public ICollection<RespostaAluno> RespostaAlunos { get; set; } = new List<RespostaAluno>();
        public int Id { get; set; }

        public void ClearReferenceCycle()
        {
            Questao = null!;
        }
    }
}