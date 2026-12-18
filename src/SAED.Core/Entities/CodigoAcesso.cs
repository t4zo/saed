using SAED.Core.Interfaces;
using System;

namespace SAED.Core.Entities
{
    // Código com que o aluno entra para fazer uma avaliação, gerado pelo aplicador na hora da
    // prova. Só o hash fica guardado: o código aparece uma vez, na tela de geração, para imprimir.
    // Vale até ValidoAte, deixa de valer depois de MaximoTentativas erros e é apagado quando a
    // prova é concluída.
    public class CodigoAcesso : IEntity
    {
        public const int MaximoTentativas = 5;

        public int Id { get; set; }
        public int AvaliacaoId { get; set; }
        public Avaliacao Avaliacao { get; set; } = null!;
        public int AlunoId { get; set; }
        public Aluno Aluno { get; set; } = null!;
        public string CodigoHash { get; set; } = null!;
        public DateTime ValidoAte { get; set; }
        public int Tentativas { get; set; }
    }
}
