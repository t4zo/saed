using Npgsql;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using Xunit;

namespace SAED.IntegrationTests
{
    // Dados: o "Aluno de Teste" (escola A) acertou a questão na avaliação 2 e errou na 3; o
    // "Aluno da Escola B" errou na avaliação 2. O diretor está vinculado só à escola A.
    public class EvolucaoEDiretorTests : IClassFixture<SaedFactory>
    {
        private readonly SaedFactory _factory;

        public EvolucaoEDiretorTests(SaedFactory factory)
        {
            _factory = factory;
        }

        [Fact]
        public async Task Evolucao_mostra_a_taxa_por_avaliacao_e_a_variacao()
        {
            await PrepararAsync();
            var admin = await _factory.CreateSaedClient().LoggedInAsync(SaedFactory.AdminEmail, SaedFactory.Senha);

            // Município: na avaliação 2, 1 acerto em 2 respostas; na 3, 0 em 1.
            var municipio = WebUtility.HtmlDecode(await admin.Http.GetStringAsync("/administrador/relatorios/evolucao"));
            Assert.Contains("TESTE.2", municipio);
            Assert.Contains("TESTE.3", municipio);
            // A avaliação 1 não tem respostas: não entra na comparação.
            Assert.DoesNotContain("TESTE.1", municipio);
            Assert.Contains(">50%<", municipio);
            Assert.Contains(">0%<", municipio);
            Assert.Contains("caiu", municipio);
            Assert.Contains("50 p.p.", municipio);

            // Só a escola A: 100% na avaliação 2, 0% na 3.
            var escolaA = WebUtility.HtmlDecode(await admin.Http.GetStringAsync($"/administrador/relatorios/evolucao?EscolaId={await EscolaAAsync()}"));
            Assert.Contains(">100%<", escolaA);
            Assert.Contains("100 p.p.", escolaA);

            // Só a avaliação 2, por descritor: sem coluna de variação.
            var umaSo = WebUtility.HtmlDecode(await admin.Http.GetStringAsync("/administrador/relatorios/evolucao?AvaliacaoIds=2&Medida=Descritor"));
            Assert.Matches(@"<th scope=""col"" class=""uk-text-center"">\s*TESTE.2", umaSo);
            Assert.DoesNotMatch(@"<th scope=""col"" class=""uk-text-center"">\s*TESTE.3", umaSo);
            Assert.DoesNotContain("Variação", umaSo);
            Assert.Contains(">50%<", umaSo);
        }

        [Fact]
        public async Task Diretor_so_ve_dados_das_escolas_vinculadas()
        {
            await PrepararAsync();
            var escolaB = await EscolaBAsync();
            var diretor = await _factory.CreateSaedClient().LoggedInAsync(SaedFactory.DiretorEmail, SaedFactory.Senha);

            var alunos = await diretor.Http.GetStringAsync("/administrador/alunos");
            Assert.Contains("Aluno de Teste", alunos);
            Assert.DoesNotContain("Aluno da Escola B", alunos);

            // Pedir a escola B na URL não fura o vínculo.
            var evolucao = WebUtility.HtmlDecode(await diretor.Http.GetStringAsync($"/administrador/relatorios/evolucao?EscolaId={escolaB}"));
            Assert.Contains("Escolas vinculadas ao seu usuário", evolucao);
            Assert.DoesNotContain($"value=\"{escolaB}\"", evolucao);
            Assert.Contains(">100%<", evolucao);
            Assert.DoesNotContain(">50%<", evolucao);

            // Escolher a avaliação leva o diretor ao painel, que só conta a escola dele.
            var selecao = await diretor.Http.GetStringAsync("/avaliacoes");
            var escolha = await diretor.Http.PostAsync("/avaliacoes", new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["id"] = "2",
                ["__RequestVerificationToken"] = SaedClient.GetAntiforgeryToken(selecao),
            }));
            Assert.Equal(HttpStatusCode.Redirect, escolha.StatusCode);
            Assert.Equal("administrador/dashboard", escolha.Headers.Location?.OriginalString.TrimStart('/'));

            var painel = await diretor.Http.GetStringAsync("/administrador/dashboard");
            Assert.Matches(@"<h1 class=""uk-margin-remove"">1</h1>\s*<p class=""uk-margin-remove uk-text-large"">Aluno</p>", painel);

            var relatorio = await diretor.Http.GetStringAsync("/administrador/relatorios/r106");
            Assert.Contains("Aluno de Teste", relatorio);
            Assert.DoesNotContain("Aluno da Escola B", relatorio);
            Assert.Contains("Somente as escolas vinculadas ao seu usuário", WebUtility.HtmlDecode(relatorio));

            // O administrador, sem vínculo, vê as duas escolas.
            var admin = await _factory.CreateSaedClient().LoggedInAsync(SaedFactory.AdminEmail, SaedFactory.Senha);
            var adminAlunos = await admin.Http.GetStringAsync("/administrador/alunos");
            Assert.Contains("Aluno da Escola B", adminAlunos);

            // A tela do diretor não abre o que o grupo dele não permite.
            var questoes = await diretor.Http.GetAsync("/administrador/questoes");
            Assert.Equal(HttpStatusCode.Redirect, questoes.StatusCode);
            Assert.Contains("accessdenied", questoes.Headers.Location?.OriginalString.ToLowerInvariant());
        }

        [Fact]
        public async Task Escolas_escolhidas_na_tela_de_usuarios_ficam_vinculadas()
        {
            await PrepararAsync();
            var escolaA = await EscolaAAsync();
            var superuser = await _factory.CreateSaedClient().LoggedInAsync(SaedFactory.SuperuserEmail, SaedFactory.Senha);

            var criar = await superuser.Http.GetStringAsync("/administrador/usuarios/create");
            Assert.Contains("Escolas", criar);
            var resposta = await superuser.Http.PostAsync("/administrador/usuarios/create", new FormUrlEncodedContent(new[]
            {
                new KeyValuePair<string, string>("Usuario.UserName", "diretora.nova@saed.local"),
                new KeyValuePair<string, string>("Usuario.Email", "diretora.nova@saed.local"),
                new KeyValuePair<string, string>("Password", SaedFactory.Senha),
                new KeyValuePair<string, string>("RolesEscolhidas", "Diretor"),
                new KeyValuePair<string, string>("EscolasEscolhidas", escolaA.ToString()),
                new KeyValuePair<string, string>("EscolasEscolhidas", "999999"),
                new KeyValuePair<string, string>("__RequestVerificationToken", SaedClient.GetAntiforgeryToken(criar)),
            }));
            Assert.Equal(HttpStatusCode.Redirect, resposta.StatusCode);

            // A escola que não existe é ignorada.
            Assert.Equal(escolaA, await LerAsync<int>(@"SELECT ue.""EscolaId"" FROM ""UsuariosEscolas"" ue
                JOIN ""AspNetUsers"" u ON u.""Id"" = ue.""UserId"" WHERE u.""Email"" = 'diretora.nova@saed.local'"));
            Assert.Equal(1L, await LerAsync<long>(@"SELECT count(*) FROM ""UsuariosEscolas"" ue
                JOIN ""AspNetUsers"" u ON u.""Id"" = ue.""UserId"" WHERE u.""Email"" = 'diretora.nova@saed.local'"));

            var userId = await LerAsync<int>(@"SELECT ""Id"" FROM ""AspNetUsers"" WHERE ""Email"" = 'diretora.nova@saed.local'");
            var editar = await superuser.Http.GetStringAsync($"/administrador/usuarios/edit/{userId}");
            Assert.Matches($@"<select id=""EscolasEscolhidas""[^>]*>\s*<option value=""{escolaA}"">", editar);
        }

        private async Task PrepararAsync()
        {
            _factory.CreateSaedClient();
            await ExecutarAsync(@"
                INSERT INTO ""Avaliacoes"" (""Id"",""Codigo"",""Status"",""CreatedDate"",""UpdatedDate"")
                    VALUES (3, 'TESTE.3', 0, now(), now()) ON CONFLICT DO NOTHING;
                INSERT INTO ""Salas"" (""Id"",""EscolaId"",""Nome"",""Capacidade"",""Area"",""CreatedDate"",""UpdatedDate"")
                    VALUES (2, (SELECT max(""Id"") FROM ""Escolas""), 'Sala da escola B', 30, 40, now(), now()) ON CONFLICT DO NOTHING;
                INSERT INTO ""Turmas"" (""Id"",""SalaId"",""EtapaId"",""TurnoId"",""FormaId"",""Nome"",""Extinta"",""CreatedDate"",""UpdatedDate"")
                    VALUES (2, 2, 8, (SELECT min(""Id"") FROM ""Turnos""), (SELECT min(""Id"") FROM ""Formas""), 'Turma B', false, now(), now()) ON CONFLICT DO NOTHING;
                INSERT INTO ""Alunos"" (""Id"",""TurmaId"",""Nome"",""Nascimento"",""Cpf_Codigo"",""Cpf_CreatedDate"",""Cpf_UpdatedDate"",""CreatedDate"",""UpdatedDate"")
                    VALUES (3, 2, 'Aluno da Escola B', DATE '2014-05-01', '111.444.777-35', now(), now(), now(), now()) ON CONFLICT DO NOTHING;
                INSERT INTO ""RespostaAlunos"" (""AvaliacaoId"",""AlunoId"",""AlternativaId"",""CreatedDate"",""UpdatedDate"")
                    VALUES (2, 3, 2, now(), now()), (3, 1, 2, now(), now()) ON CONFLICT DO NOTHING;
                INSERT INTO ""UsuariosEscolas"" (""UserId"",""EscolaId"",""CreatedDate"",""UpdatedDate"")
                    SELECT ""Id"", (SELECT min(""Id"") FROM ""Escolas""), now(), now() FROM ""AspNetUsers"" WHERE ""Email"" = 'diretor.teste@saed.local'
                    ON CONFLICT DO NOTHING;");
        }

        private Task<int> EscolaAAsync() => LerAsync<int>(@"SELECT min(""Id"") FROM ""Escolas""");
        private Task<int> EscolaBAsync() => LerAsync<int>(@"SELECT max(""Id"") FROM ""Escolas""");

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
            var valor = await comando.ExecuteScalarAsync();
            return valor is System.DBNull or null ? default! : (T)valor;
        }
    }
}
