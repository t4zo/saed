using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SAED.Core.Entities;
using SAED.Persistence.Identity;

namespace SAED.Persistence.Data.FluentConfigurations
{
    public class UsuarioEscolaConfiguration : IEntityTypeConfiguration<UsuarioEscola>
    {
        public void Configure(EntityTypeBuilder<UsuarioEscola> builder)
        {
            builder.ToTable("UsuariosEscolas");

            builder.HasKey(vinculo => new { vinculo.UserId, vinculo.EscolaId });

            builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(vinculo => vinculo.UserId).OnDelete(DeleteBehavior.Cascade);
            builder.HasOne(vinculo => vinculo.Escola).WithMany().HasForeignKey(vinculo => vinculo.EscolaId).OnDelete(DeleteBehavior.Cascade);
        }
    }
}
