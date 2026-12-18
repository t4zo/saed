using SAED.Core.Interfaces;

namespace SAED.Core.Entities
{
    // Resposta dada durante a aplicação, gravada assim que o aluno confirma a questão. Uma por
    // questão: responder de novo troca a alternativa. Ao finalizar a prova, as respostas passam
    // para RespostaAluno (a tabela que os relatórios leem) e saem daqui.
    public class RespostaEmAndamento : IManyToMany
    {
        public int AvaliacaoId { get; set; }
        public Avaliacao Avaliacao { get; set; } = null!;
        public int AlunoId { get; set; }
        public Aluno Aluno { get; set; } = null!;
        public int QuestaoId { get; set; }
        public Questao Questao { get; set; } = null!;
        public int AlternativaId { get; set; }
        public Alternativa Alternativa { get; set; } = null!;
    }
}
