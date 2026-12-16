using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SAED.Core.Entities;

namespace SAED.Persistence.Data.FluentConfigurations
{
    public class RegistroAuditoriaConfiguration : IEntityTypeConfiguration<RegistroAuditoria>
    {
        public void Configure(EntityTypeBuilder<RegistroAuditoria> builder)
        {
            builder.ToTable("Auditoria");
            builder.HasKey(registro => registro.Id);
            builder.Property(registro => registro.Usuario).HasMaxLength(256).IsRequired();
            builder.Property(registro => registro.Acao).HasMaxLength(16).IsRequired();
            builder.Property(registro => registro.Entidade).HasMaxLength(128).IsRequired();
            builder.Property(registro => registro.Chave).HasMaxLength(128);
            builder.Property(registro => registro.Alteracoes).HasColumnType("jsonb");

            // A tela lista do mais novo para o mais antigo e filtra por período, entidade e registro.
            builder.HasIndex(registro => registro.Data);
            builder.HasIndex(registro => new { registro.Entidade, registro.Chave });
        }
    }
}
