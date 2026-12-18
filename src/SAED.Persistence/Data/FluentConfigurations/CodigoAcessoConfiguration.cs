using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SAED.Core.Entities;

namespace SAED.Persistence.Data.FluentConfigurations
{
    public class CodigoAcessoConfiguration : IEntityTypeConfiguration<CodigoAcesso>
    {
        public void Configure(EntityTypeBuilder<CodigoAcesso> builder)
        {
            builder.ToTable("CodigosAcesso");

            builder.Property(codigo => codigo.CodigoHash).IsRequired();

            // Um código por aluno e avaliação: gerar de novo substitui o anterior.
            builder.HasIndex(codigo => new { codigo.AlunoId, codigo.AvaliacaoId }).IsUnique();
            builder.HasIndex(codigo => codigo.ValidoAte);

            builder.HasOne(codigo => codigo.Avaliacao).WithMany().HasForeignKey(codigo => codigo.AvaliacaoId).OnDelete(DeleteBehavior.Cascade);
            builder.HasOne(codigo => codigo.Aluno).WithMany().HasForeignKey(codigo => codigo.AlunoId).OnDelete(DeleteBehavior.Cascade);
        }
    }
}
