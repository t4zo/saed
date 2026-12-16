using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using SAED.Core.Entities;
using SAED.Persistence.Data;
using SAED.Web;
using SAED.Web.Services;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Xunit;

namespace SAED.IntegrationTests
{
    // Sobe a aplicação inteira (TestServer) contra um PostgreSQL real, num banco
    // criado só para esta execução e apagado no fim.
    //
    // Conexão: variável SAED_TEST_POSTGRES (sem Database). Padrão: postgres local
    // do docker-compose (docker compose up -d db).
    public class SaedFactory : WebApplicationFactory<Program>, IAsyncLifetime
    {
        public const string AdminEmail = "admin.teste@saed.local";
        public const string AplicadorEmail = "aplicador.teste@saed.local";
        public const string AlunoCpf = "52998224725";
        public const string SuperuserEmail = "super.teste@saed.local";
        public const string DiretorEmail = "diretor.teste@saed.local";
        public const string Senha = "SenhaDeTeste123";
        public const int AvaliacaoId = 1;
        public const int AvaliacaoRespondidaId = 2;

        private readonly string _baseConnection;
        private readonly string _database = $"saed_tests_{Guid.NewGuid():N}";

        public SaedFactory()
        {
            _baseConnection = Environment.GetEnvironmentVariable("SAED_TEST_POSTGRES")
                ?? "Host=localhost;Port=5432;Username=postgres;Password=123qwe";
        }

        public string ConnectionString => new NpgsqlConnectionStringBuilder(_baseConnection) { Database = _database }.ConnectionString;

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            // Produção, mas sem dados de demonstração e com usuários só de teste.
            builder.UseEnvironment(Environments.Production);
            builder.ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:DefaultConnection"] = ConnectionString,
                    ["AppOptions:Users:0:UserName"] = AdminEmail,
                    ["AppOptions:Users:0:Email"] = AdminEmail,
                    ["AppOptions:Users:0:Password"] = Senha,
                    ["AppOptions:Users:0:Roles:0"] = "Administrador",
                    ["AppOptions:Users:1:UserName"] = AplicadorEmail,
                    ["AppOptions:Users:1:Email"] = AplicadorEmail,
                    ["AppOptions:Users:1:Password"] = Senha,
                    ["AppOptions:Users:1:Roles:0"] = "Aplicador",
                    ["AppOptions:Users:2:UserName"] = AlunoCpf,
                    ["AppOptions:Users:2:Email"] = AlunoCpf,
                    ["AppOptions:Users:2:Roles:0"] = "Aluno",
                    ["AppOptions:Users:3:UserName"] = SuperuserEmail,
                    ["AppOptions:Users:3:Email"] = SuperuserEmail,
                    ["AppOptions:Users:3:Password"] = Senha,
                    ["AppOptions:Users:3:Roles:0"] = "Superuser",
                    ["AppOptions:Users:4:UserName"] = DiretorEmail,
                    ["AppOptions:Users:4:Email"] = DiretorEmail,
                    ["AppOptions:Users:4:Password"] = Senha,
                    ["AppOptions:Users:4:Roles:0"] = "Diretor",
                });
            });
        }

        // O Main não roda sob o WebApplicationFactory: aplica migrations e seed aqui.
        protected override IHost CreateHost(IHostBuilder builder)
        {
            var host = base.CreateHost(builder);
            Program.PrepareDatabaseAsync(host).GetAwaiter().GetResult();
            SeedTestDataAsync(host).GetAwaiter().GetResult();
            return host;
        }

        // Em Production o seed não cria avaliações: uma avaliação vazia para os testes.
        private static async Task SeedTestDataAsync(IHost host)
        {
            using var scope = host.Services.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            if (await context.Avaliacoes.AnyAsync(x => x.Id == AvaliacaoId))
            {
                return;
            }

            context.Avaliacoes.Add(new Avaliacao(AvaliacaoId, "TESTE.1", StatusAvaliacao.EmAndamento));
            context.Avaliacoes.Add(new Avaliacao(AvaliacaoRespondidaId, "TESTE.2", StatusAvaliacao.EmAndamento));
            await context.SaveChangesAsync();

            // O aluno de teste (CPF AlunoCpf) já respondeu a avaliação 2: uma questão de 2º ano,
            // uma alternativa certa marcada. Dá dados reais aos relatórios dessa avaliação.
            await context.Database.ExecuteSqlRawAsync(@"
                INSERT INTO ""Salas"" (""Id"",""EscolaId"",""Nome"",""Capacidade"",""Area"",""CreatedDate"",""UpdatedDate"")
                    VALUES (1, (SELECT min(""Id"") FROM ""Escolas""), 'Sala de teste', 30, 40, now(), now());
                INSERT INTO ""Turmas"" (""Id"",""SalaId"",""EtapaId"",""TurnoId"",""FormaId"",""Nome"",""Extinta"",""CreatedDate"",""UpdatedDate"")
                    VALUES (1, 1, 8, (SELECT min(""Id"") FROM ""Turnos""), (SELECT min(""Id"") FROM ""Formas""), 'Turma de teste', false, now(), now());
                INSERT INTO ""Alunos"" (""Id"",""TurmaId"",""Nome"",""Nascimento"",""Cpf_Codigo"",""Cpf_CreatedDate"",""Cpf_UpdatedDate"",""CreatedDate"",""UpdatedDate"")
                    VALUES (1, 1, 'Aluno de Teste', DATE '2014-03-01', '529.982.247-25', now(), now(), now(), now());
                INSERT INTO ""Questoes"" (""Id"",""DescritorId"",""EtapaId"",""Item"",""Enunciado"",""Habilitada"",""CreatedDate"",""UpdatedDate"")
                    VALUES (1, (SELECT min(""Id"") FROM ""Descritores""), 8, 'Q1', 'Enunciado de teste', true, now(), now());
                INSERT INTO ""Alternativas"" (""Id"",""Descricao"",""Correta"",""QuestaoId"",""CreatedDate"",""UpdatedDate"")
                    VALUES (1, 'Certa', true, 1, now(), now()), (2, 'Errada', false, 1, now(), now());
                INSERT INTO ""RespostaAlunos"" (""AvaliacaoId"",""AlunoId"",""AlternativaId"",""CreatedDate"",""UpdatedDate"")
                    VALUES (2, 1, 1, now(), now());");
        }

        // Código de acesso do aluno, como o aplicador geraria na tela de códigos.
        public async Task<string> GerarCodigoAsync(int avaliacaoId = AvaliacaoId, int alunoId = 1, TimeSpan? validade = null)
        {
            using var scope = Services.CreateScope();
            var codigos = scope.ServiceProvider.GetRequiredService<CodigosDeAcesso>();
            var gerados = await codigos.GerarAsync(avaliacaoId, new[] { alunoId }, validade ?? TimeSpan.FromHours(4));
            return gerados[0].Codigo;
        }

        // Sessão de aluno na avaliação 1, entrando pela página do aluno.
        public async Task<SaedClient> CreateAlunoClientAsync(int avaliacaoId = AvaliacaoId)
        {
            var client = CreateSaedClient();
            var codigo = await GerarCodigoAsync(avaliacaoId);
            return await client.AlunoLoggedInAsync(AlunoCpf, codigo);
        }

        public SaedClient CreateSaedClient()
        {
            // HTTPS: os cookies saem com Secure e não seriam reenviados em http.
            var client = CreateClient(new WebApplicationFactoryClientOptions
            {
                AllowAutoRedirect = false,
                BaseAddress = new Uri("https://localhost"),
            });
            return new SaedClient(client);
        }

        public Task InitializeAsync() => Task.CompletedTask;

        async Task IAsyncLifetime.DisposeAsync()
        {
            await base.DisposeAsync();

            NpgsqlConnection.ClearAllPools();
            await using var connection = new NpgsqlConnection(_baseConnection);
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand($"DROP DATABASE IF EXISTS \"{_database}\" WITH (FORCE)", connection);
            await command.ExecuteNonQueryAsync();
        }
    }
}
