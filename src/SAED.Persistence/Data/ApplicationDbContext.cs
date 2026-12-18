using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using SAED.Core.Constants;
using SAED.Core.Entities;
using SAED.Core.Interfaces;
using SAED.Persistence.Identity;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;

namespace SAED.Persistence.Data
{
    public class ApplicationDbContext : IdentityDbContext<ApplicationUser, ApplicationRole, int>, IDataProtectionKeyContext
    {
        private readonly IConfiguration _configuration;
        private readonly IHttpContextAccessor _httpContextAccessor;

        public DbSet<Avaliacao> Avaliacoes { get; set; }
        public DbSet<Curso> Cursos { get; set; }
        public DbSet<Segmento> Segmentos { get; set; }
        public DbSet<Etapa> Etapas { get; set; }
        public DbSet<AvaliacaoDisciplinaEtapa> AvaliacaoDisciplinasEtapas { get; set; }
        public DbSet<Distrito> Distritos { get; set; }
        public DbSet<Escola> Escolas { get; set; }
        public DbSet<Disciplina> Disciplinas { get; set; }
        public DbSet<Tema> Temas { get; set; }
        public DbSet<Descritor> Descritores { get; set; }
        public DbSet<Questao> Questoes { get; set; }
        public DbSet<Alternativa> Alternativas { get; set; }
        public DbSet<Forma> Formas { get; set; }
        public DbSet<Turma> Turmas { get; set; }
        public DbSet<Sala> Salas { get; set; }
        public DbSet<Aluno> Alunos { get; set; }
        public DbSet<Turno> Turnos { get; set; }
        public DbSet<RespostaAluno> RespostaAlunos { get; set; }
        public DbSet<RespostaEmAndamento> RespostasEmAndamento { get; set; }
        public DbSet<RegistroAuditoria> Auditoria { get; set; }
        public DbSet<UsuarioEscola> UsuariosEscolas { get; set; }
        public DbSet<CodigoAcesso> CodigosAcesso { get; set; }

        // Chaves do ASP.NET Core Data Protection (cookies de login, sessão e antiforgery).
        public DbSet<DataProtectionKey> DataProtectionKeys { get; set; }

        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options, IConfiguration configuration, IHttpContextAccessor httpContextAccessor) : base(options)
        {
            _configuration = configuration;
            _httpContextAccessor = httpContextAccessor;
        }

        protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
        {
            base.ConfigureConventions(configurationBuilder);

            // As colunas são "timestamp with time zone". Desde o Npgsql 6 só é possível gravar DateTime
            // com Kind=Utc nelas; antes isso era contornado com Npgsql.EnableLegacyTimestampBehavior.
            // Este conversor grava sempre em UTC e lê com Kind=Utc.
            configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
        }

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);

            var entities = builder.Model.GetEntityTypes();

            foreach (var entity in entities)
            {
                if (entity.ClrType == typeof(RegistroAuditoria))
                {
                    continue;
                }

                if (entity is IManyToMany)
                {
                    entity.FindProperty("Id")?.SetIdentityStartValue(DatabaseConstants.StartIdValue);
                }

                entity.AddProperty("CreatedBy", typeof(string));
                entity.AddProperty("UpdatedBy", typeof(string));
                entity.AddProperty("CreatedDate", typeof(DateTime));
                entity.AddProperty("UpdatedDate", typeof(DateTime));

                entity.FindProperty("Id")?.SetIdentityStartValue(1000);
            }

            builder.ApplyConfigurationsFromAssembly(Assembly.GetExecutingAssembly());
        }

        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        {
            base.OnConfiguring(optionsBuilder);

            optionsBuilder.UseNpgsql(_configuration.GetConnectionString("DefaultConnection"));
        }

        public override int SaveChanges(bool acceptAllChangesOnSuccess)
        {
            ApplyAuditFields();

            var usuario = UsuarioAutenticado();
            // Com acceptAllChangesOnSuccess = false as entradas continuam "Added" e o segundo SaveChanges as gravaria de novo.
            var pendentes = usuario is null || !acceptAllChangesOnSuccess ? new List<Auditor.Pendente>() : Auditor.Capturar(ChangeTracker);
            if (pendentes.Count == 0)
            {
                return base.SaveChanges(acceptAllChangesOnSuccess);
            }

            using var transacao = Database.CurrentTransaction is null ? Database.BeginTransaction() : null;
            var alteradas = base.SaveChanges(acceptAllChangesOnSuccess);
            Auditoria.AddRange(Auditor.Gerar(pendentes, usuario!, DateTime.UtcNow));
            base.SaveChanges(true);
            transacao?.Commit();
            return alteradas;
        }

        // A mudança e o registro de auditoria entram juntos: numa transação própria ou na que já estiver aberta.
        public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
        {
            ApplyAuditFields();

            var usuario = UsuarioAutenticado();
            // Com acceptAllChangesOnSuccess = false as entradas continuam "Added" e o segundo SaveChanges as gravaria de novo.
            var pendentes = usuario is null || !acceptAllChangesOnSuccess ? new List<Auditor.Pendente>() : await Auditor.CapturarAsync(ChangeTracker, cancellationToken);
            if (pendentes.Count == 0)
            {
                return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
            }

            await using var transacao = Database.CurrentTransaction is null ? await Database.BeginTransactionAsync(cancellationToken) : null;
            var alteradas = await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
            Auditoria.AddRange(Auditor.Gerar(pendentes, usuario!, DateTime.UtcNow));
            await base.SaveChangesAsync(true, cancellationToken);
            if (transacao is not null)
            {
                await transacao.CommitAsync(cancellationToken);
            }

            return alteradas;
        }

        // Só mudanças feitas por alguém logado vão para a auditoria. O seed na inicialização e as
        // tentativas de login (contador de falhas) ficam de fora.
        private string? UsuarioAutenticado()
        {
            var usuario = _httpContextAccessor.HttpContext?.User;
            return usuario?.Identity?.IsAuthenticated == true ? usuario.FindFirst(ClaimTypes.Name)?.Value ?? usuario.Identity.Name : null;
        }

        // Preenche CreatedBy/CreatedDate/UpdatedBy/UpdatedDate. Tipos "owned" (ex.: Cpf) não têm essas
        // colunas: antes, Property("CreatedBy") lançava exceção para eles e um catch vazio interrompia
        // a auditoria das demais entidades sem aviso.
        private void ApplyAuditFields()
        {
            var userName = _httpContextAccessor.HttpContext?.User?.FindFirst(ClaimTypes.Name)?.Value ?? "Desconhecido";
            var now = DateTime.UtcNow;

            foreach (var entry in ChangeTracker.Entries().Where(e => e.State is EntityState.Added or EntityState.Modified))
            {
                if (entry.Metadata.FindProperty("UpdatedBy") is null)
                {
                    continue;
                }

                entry.Property("UpdatedBy").CurrentValue = userName;
                entry.Property("UpdatedDate").CurrentValue = now;

                if (entry.State == EntityState.Added)
                {
                    entry.Property("CreatedBy").CurrentValue = userName;
                    entry.Property("CreatedDate").CurrentValue = now;
                }
            }
        }

        //private void UseHiLoStartingSequence(ModelBuilder modelBuilder)
        //{
        //    modelBuilder.HasSequence<int>("DbHiLoSequence").StartsAt(1000).IncrementsBy(1);
        //    NpgsqlModelBuilderExtensions.UseHiLo(modelBuilder, "DbHiLoSequence");
        //}
    }
}