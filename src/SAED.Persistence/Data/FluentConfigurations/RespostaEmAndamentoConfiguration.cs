using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SAED.Core.Entities;

namespace SAED.Persistence.Data.FluentConfigurations
{
    public class RespostaEmAndamentoConfiguration : IEntityTypeConfiguration<RespostaEmAndamento>
    {
        public void Configure(EntityTypeBuilder<RespostaEmAndamento> builder)
        {
            builder.ToTable("RespostasEmAndamento");

            builder.HasKey(resposta => new { resposta.AvaliacaoId, resposta.AlunoId, resposta.QuestaoId });

            // Dado provisório: remover aluno, avaliação, questão ou alternativa leva junto a prova em andamento.
            builder.HasOne(resposta => resposta.Avaliacao).WithMany().HasForeignKey(resposta => resposta.AvaliacaoId).OnDelete(DeleteBehavior.Cascade);
            builder.HasOne(resposta => resposta.Aluno).WithMany().HasForeignKey(resposta => resposta.AlunoId).OnDelete(DeleteBehavior.Cascade);
            builder.HasOne(resposta => resposta.Questao).WithMany().HasForeignKey(resposta => resposta.QuestaoId).OnDelete(DeleteBehavior.Cascade);
            builder.HasOne(resposta => resposta.Alternativa).WithMany().HasForeignKey(resposta => resposta.AlternativaId).OnDelete(DeleteBehavior.Cascade);
        }
    }
}
