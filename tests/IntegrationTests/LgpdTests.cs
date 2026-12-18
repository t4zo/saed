using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using SAED.Persistence.Data;
using SAED.Web.Options;
using SAED.Web.Services;
using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using Xunit;

namespace SAED.IntegrationTests
{
    // Aviso de privacidade, dados mínimos nas listas e limpeza do que passou do prazo de guarda.
    public class LgpdTests : IClassFixture<SaedFactory>
    {
        private readonly SaedFactory _factory;

        public LgpdTests(SaedFactory factory)
        {
            _factory = factory;
        }

        [Fact]
        public async Task Aviso_de_privacidade_e_publico_e_mostra_os_prazos()
        {
            var client = _factory.CreateSaedClient();

            var resposta = await client.Http.GetAsync("/privacidade");

            Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
            var html = WebUtility.HtmlDecode(await resposta.Content.ReadAsStringAsync());
            Assert.Contains("Privacidade e proteção de dados", html);
            Assert.Contains("Histórico de alterações: 730 dias", html);
            Assert.Contains("href=\"/privacidade\"", await client.Http.GetStringAsync("/"));
            Assert.Contains("href=\"/privacidade\"", await client.Http.GetStringAsync("/aluno"));
        }

        [Fact]
        public async Task Aluno_na_prova_tambem_abre_o_aviso()
        {
            var aluno = await _factory.CreateAlunoClientAsync();

            Assert.Equal(HttpStatusCode.OK, (await aluno.Http.GetAsync("/privacidade")).StatusCode);
        }

        [Fact]
        public async Task Lista_de_alunos_da_selecao_nao_leva_cpf()
        {
            var client = await _factory.CreateSaedClient().LoggedInAsync(SaedFactory.AplicadorEmail, SaedFactory.Senha);
            var avaliacoes = await client.Http.GetStringAsync("/avaliacoes");
            await client.Http.PostAsync("/avaliacoes", new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["id"] = SaedFactory.AvaliacaoId.ToString(),
                ["__RequestVerificationToken"] = SaedClient.GetAntiforgeryToken(avaliacoes),
            }));

            var json = await client.Http.GetStringAsync("/api/v1/alunos?turmaId=1");

            Assert.Contains("Aluno de Teste", json);
            Assert.DoesNotContain("529", json);
            Assert.DoesNotContain("Nascimento", json);
        }

        [Fact]
        public async Task Limpeza_apaga_so_o_que_passou_do_prazo()
        {
            _factory.CreateSaedClient();
            await ExecutarAsync(@"
                INSERT INTO ""Auditoria"" (""Data"",""Usuario"",""Acao"",""Entidade"",""Chave"",""Alteracoes"")
                    VALUES (now() - interval '800 days', 'antigo', 'Criação', 'Teste', '1', '[]'),
                           (now() - interval '10 days', 'recente', 'Criação', 'Teste', '2', '[]');
                INSERT INTO ""AvaliacaoQuestao"" (""AvaliacoesId"",""QuestoesId"",""CreatedDate"",""UpdatedDate"")
                    VALUES (1, 1, now(), now()) ON CONFLICT DO NOTHING;
                INSERT INTO ""Alunos"" (""Id"",""TurmaId"",""Nome"",""Nascimento"",""CreatedDate"",""UpdatedDate"")
                    VALUES (20, 1, 'Abandonou', DATE '2014-05-01', now(), now()), (21, 1, 'Fazendo', DATE '2014-05-01', now(), now())
                    ON CONFLICT DO NOTHING;
                INSERT INTO ""RespostasEmAndamento"" (""AvaliacaoId"",""AlunoId"",""QuestaoId"",""AlternativaId"",""CreatedDate"",""UpdatedDate"")
                    VALUES (1, 20, 1, 1, now() - interval '40 days', now() - interval '40 days'),
                           (1, 21, 1, 2, now() - interval '40 days', now() - interval '1 day');");
            await _factory.GerarCodigoAsync(alunoId: 20, validade: TimeSpan.FromDays(-3));
            await _factory.GerarCodigoAsync(alunoId: 21);

            using var scope = _factory.Services.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var resultado = await LimpezaDeDados.LimparAsync(context, new RetencaoOptions(), DateTime.UtcNow);

            Assert.Equal(1, resultado.Auditoria);
            Assert.Equal(1, resultado.ProvasEmAndamento);
            Assert.Equal(1, resultado.Codigos);
            Assert.Equal(0L, await LerAsync<long>(@"SELECT count(*) FROM ""Auditoria"" WHERE ""Usuario"" = 'antigo'"));
            Assert.Equal(1L, await LerAsync<long>(@"SELECT count(*) FROM ""Auditoria"" WHERE ""Usuario"" = 'recente'"));
            Assert.Equal(0L, await LerAsync<long>(@"SELECT count(*) FROM ""RespostasEmAndamento"" WHERE ""AlunoId"" = 20"));
            Assert.Equal(1L, await LerAsync<long>(@"SELECT count(*) FROM ""RespostasEmAndamento"" WHERE ""AlunoId"" = 21"));
            Assert.Equal(1L, await LerAsync<long>(@"SELECT count(*) FROM ""CodigosAcesso"" WHERE ""AlunoId"" = 21"));

            // Prazo 0: aquele item não é limpo.
            var nada = await LimpezaDeDados.LimparAsync(context, new RetencaoOptions { AuditoriaDias = 0, ProvasEmAndamentoDias = 0, CodigosVencidosDias = 0 }, DateTime.UtcNow.AddYears(10));
            Assert.Equal(new LimpezaDeDados.Resultado(0, 0, 0), nada);
        }

        private async Task ExecutarAsync(string sql)
        {
            await using var conexao = new NpgsqlConnection(_factory.ConnectionString);
            await conexao.OpenAsync();
            await using var comando = new NpgsqlCommand(sql, conexao);
            await comando.ExecuteNonQueryAsync();
        }

        private async Task<T> LerAsync<T>(string sql)
        {
            await using var conexao = new NpgsqlConnection(_factory.ConnectionString);
            await conexao.OpenAsync();
            await using var comando = new NpgsqlCommand(sql, conexao);
            return (T)(await comando.ExecuteScalarAsync())!;
        }
    }

    // Um administrador vinculado a uma escola só cadastra nela. Classe à parte: o vínculo
    // restringe o administrador de teste no banco desta classe.
    public class EscopoNosCadastrosTests : IClassFixture<SaedFactory>
    {
        private readonly SaedFactory _factory;

        public EscopoNosCadastrosTests(SaedFactory factory)
        {
            _factory = factory;
        }

        [Fact]
        public async Task Administrador_vinculado_a_outra_escola_nao_ve_nem_altera_a_turma_de_teste()
        {
            _factory.CreateSaedClient();
            var escolaDaTurma = await LerAsync<int>(@"SELECT ""EscolaId"" FROM ""Salas"" WHERE ""Id"" = 1");
            var outraEscola = await LerAsync<int>($@"SELECT min(""Id"") FROM ""Escolas"" WHERE ""Id"" <> {escolaDaTurma}");
            await ExecutarAsync($@"INSERT INTO ""UsuariosEscolas"" (""UserId"",""EscolaId"",""CreatedDate"",""UpdatedDate"")
                SELECT ""Id"", {outraEscola}, now(), now() FROM ""AspNetUsers"" WHERE ""UserName"" = '{SaedFactory.AdminEmail}'");
            var admin = await _factory.CreateSaedClient().LoggedInAsync(SaedFactory.AdminEmail, SaedFactory.Senha);

            Assert.DoesNotContain("Turma de teste", await admin.Http.GetStringAsync("/administrador/turmas"));
            Assert.DoesNotContain("Sala de teste", await admin.Http.GetStringAsync("/administrador/salas"));
            Assert.DoesNotContain("Aluno de Teste", await admin.Http.GetStringAsync("/administrador/alunos"));
            Assert.Equal(HttpStatusCode.NotFound, (await admin.Http.GetAsync("/administrador/alunos/edit/1")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await admin.Http.GetAsync("/administrador/turmas/edit/1")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await admin.Http.GetAsync("/administrador/salas/delete/1")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await admin.Http.GetAsync($"/administrador/escolas/edit/{escolaDaTurma}")).StatusCode);
            Assert.Equal("[]", await admin.Http.GetStringAsync($"/api/v1/salas?escolaId={escolaDaTurma}"));

            // Remover a turma de outra escola pelo formulário também não passa.
            var pagina = await admin.Http.GetStringAsync("/administrador/turmas");
            var remover = await admin.Http.PostAsync("/administrador/turmas/delete/1", new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = SaedClient.GetAntiforgeryToken(pagina),
            }));
            Assert.Equal(HttpStatusCode.NotFound, remover.StatusCode);
            Assert.Equal(1L, await LerAsync<long>(@"SELECT count(*) FROM ""Turmas"" WHERE ""Id"" = 1"));

            // Criar escola é da secretaria.
            var criar = await admin.Http.GetAsync("/administrador/escolas/create");
            Assert.Equal(HttpStatusCode.Redirect, criar.StatusCode);
            Assert.Contains("accessdenied", criar.Headers.Location?.OriginalString.ToLowerInvariant());

            // Vinculado também à escola da turma: volta a ver e editar.
            await ExecutarAsync($@"INSERT INTO ""UsuariosEscolas"" (""UserId"",""EscolaId"",""CreatedDate"",""UpdatedDate"")
                SELECT ""Id"", {escolaDaTurma}, now(), now() FROM ""AspNetUsers"" WHERE ""UserName"" = '{SaedFactory.AdminEmail}'");
            var deNovo = await _factory.CreateSaedClient().LoggedInAsync(SaedFactory.AdminEmail, SaedFactory.Senha);
            Assert.Equal(HttpStatusCode.OK, (await deNovo.Http.GetAsync("/administrador/turmas/edit/1")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await deNovo.Http.GetAsync("/administrador/alunos/edit/1")).StatusCode);
        }

        private async Task ExecutarAsync(string sql)
        {
            await using var conexao = new NpgsqlConnection(_factory.ConnectionString);
            await conexao.OpenAsync();
            await using var comando = new NpgsqlCommand(sql, conexao);
            await comando.ExecuteNonQueryAsync();
        }

        private async Task<T> LerAsync<T>(string sql)
        {
            await using var conexao = new NpgsqlConnection(_factory.ConnectionString);
            await conexao.OpenAsync();
            await using var comando = new NpgsqlCommand(sql, conexao);
            return (T)(await comando.ExecuteScalarAsync())!;
        }
    }
}
