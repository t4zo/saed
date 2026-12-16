using Npgsql;
using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Xunit;

namespace SAED.IntegrationTests
{
    // O aluno entra com CPF e o código de acesso que o aplicador gerou. A sessão fica presa a ele
    // e à avaliação do código, e termina quando ele conclui a prova.
    public class CodigoAcessoTests : IClassFixture<SaedFactory>
    {
        // Alunos extras desta classe, cada teste com o seu para não depender da ordem.
        private const int AlunoBloqueio = 3;   // CPF 111.444.777-35
        private const int AlunoConclusao = 4;  // CPF 390.533.447-05, sem conta: a conta nasce no login
        private const int AlunoExcluido = 5;   // CPF 123.456.789-09
        private const int AlunoDoAplicador = 6; // CPF 987.654.321-00

        private readonly SaedFactory _factory;

        public CodigoAcessoTests(SaedFactory factory)
        {
            _factory = factory;
        }

        [Fact]
        public async Task Aluno_entra_com_codigo_e_so_ve_a_propria_prova()
        {
            await PrepararAsync();
            var codigo = await _factory.GerarCodigoAsync();
            var client = _factory.CreateSaedClient();

            // CPF com pontuação e código em minúsculas também valem.
            var login = await client.LoginDoAlunoAsync("529.982.247-25", codigo.ToLowerInvariant());
            Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);
            Assert.Equal("/aplicador/selecao/1", login.Headers.Location?.OriginalString);

            var selecao = await client.Http.GetStringAsync("/aplicador/selecao/1");
            Assert.Contains("Olá, Aluno de Teste", WebUtility.HtmlDecode(selecao));
            Assert.DoesNotContain("Códigos de acesso para os alunos", WebUtility.HtmlDecode(selecao));

            // Outro aluno, a lista de avaliações: de volta à própria seleção.
            await AssertRedirecionaAsync(client, "/aplicador/selecao/2", "/aplicador/selecao/1");
            await AssertRedirecionaAsync(client, "/avaliacoes", "/aplicador/selecao/1");

            // Lista de alunos da turma, tela de códigos, telas do administrador: proibidas.
            AssertNegado(await client.Http.GetAsync("/api/v1/alunos?turmaId=1"));
            AssertNegado(await client.Http.GetAsync("/aplicador/codigosacesso"));
            AssertNegado(await client.Http.GetAsync("/administrador/dashboard"));

            // Responder como outro aluno é recusado; como ele mesmo, segue para a prova.
            var outro = await EscolherAlunoAsync(client, selecao, alunoId: 2);
            Assert.Equal(HttpStatusCode.Forbidden, outro.StatusCode);

            var proprio = await EscolherAlunoAsync(client, selecao, alunoId: 1);
            Assert.Equal(HttpStatusCode.Redirect, proprio.StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await client.Http.GetAsync("/aplicador/dashboard")).StatusCode);
        }

        [Fact]
        public async Task Codigo_errado_conta_tentativa_e_bloqueia_depois_de_cinco()
        {
            await PrepararAsync();
            var codigo = await _factory.GerarCodigoAsync(alunoId: AlunoBloqueio);
            var client = _factory.CreateSaedClient();

            for (var i = 0; i < 5; i++)
            {
                var errado = await client.LoginDoAlunoAsync("11144477735", "ZZZZZZ");
                Assert.Equal(HttpStatusCode.OK, errado.StatusCode);
                Assert.Contains("CPF ou código incorreto", WebUtility.HtmlDecode(await errado.Content.ReadAsStringAsync()));
            }

            Assert.Equal(5, await LerAsync<int>($@"SELECT ""Tentativas"" FROM ""CodigosAcesso"" WHERE ""AlunoId"" = {AlunoBloqueio}"));

            // Depois de cinco erros nem o código certo vale: o aplicador gera outro.
            var certo = await client.LoginDoAlunoAsync("11144477735", codigo);
            Assert.Equal(HttpStatusCode.OK, certo.StatusCode);

            var novo = await _factory.GerarCodigoAsync(alunoId: AlunoBloqueio);
            Assert.Equal(HttpStatusCode.Redirect, (await _factory.CreateSaedClient().LoginDoAlunoAsync("11144477735", novo)).StatusCode);
        }

        [Fact]
        public async Task Codigo_vencido_ou_de_prova_concluida_nao_entra()
        {
            await PrepararAsync();

            var vencido = await _factory.GerarCodigoAsync(alunoId: AlunoBloqueio, validade: TimeSpan.FromMinutes(-1));
            var resposta = await _factory.CreateSaedClient().LoginDoAlunoAsync("11144477735", vencido);
            Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
            Assert.Contains("código vencido", WebUtility.HtmlDecode(await resposta.Content.ReadAsStringAsync()));

            // O aluno de teste já respondeu a avaliação 2.
            var concluida = await _factory.GerarCodigoAsync(avaliacaoId: SaedFactory.AvaliacaoRespondidaId);
            resposta = await _factory.CreateSaedClient().LoginDoAlunoAsync(SaedFactory.AlunoCpf, concluida);
            Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
            Assert.Contains("Esta prova já foi concluída.", WebUtility.HtmlDecode(await resposta.Content.ReadAsStringAsync()));
        }

        [Fact]
        public async Task Login_com_cpf_e_senha_nao_existe_mais()
        {
            await PrepararAsync();

            var resposta = await _factory.CreateSaedClient().LoginAsync(SaedFactory.AlunoCpf, SaedFactory.AlunoCpf);

            Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
            Assert.Contains("Alunos entram pela página do aluno", WebUtility.HtmlDecode(await resposta.Content.ReadAsStringAsync()));
            Assert.Null(await LerAsync<string>($@"SELECT ""PasswordHash"" FROM ""AspNetUsers"" WHERE ""UserName"" = '{SaedFactory.AlunoCpf}'"));
        }

        [Fact]
        public async Task Concluir_a_prova_encerra_a_sessao_e_apaga_o_codigo()
        {
            await PrepararAsync();
            var codigo = await _factory.GerarCodigoAsync(alunoId: AlunoConclusao);
            var client = await _factory.CreateSaedClient().AlunoLoggedInAsync("39053344705", codigo);

            // Cadastro sem conta: a conta nasce no login, sem senha.
            Assert.Equal(1L, await LerAsync<long>(@"SELECT count(*) FROM ""AspNetUsers"" WHERE ""UserName"" = '39053344705' AND ""PasswordHash"" IS NULL"));

            var selecao = await client.Http.GetStringAsync($"/aplicador/selecao/{AlunoConclusao}");
            Assert.Equal(HttpStatusCode.Redirect, (await EscolherAlunoAsync(client, selecao, AlunoConclusao)).StatusCode);

            var painel = await client.Http.GetStringAsync("/aplicador/dashboard");
            var disciplinaId = await LerAsync<int>(@"SELECT t.""DisciplinaId"" FROM ""Questoes"" q
                JOIN ""Descritores"" d ON d.""Id"" = q.""DescritorId"" JOIN ""Temas"" t ON t.""Id"" = d.""TemaId"" WHERE q.""Id"" = 1");
            var questao = await client.Http.GetStringAsync($"/aplicacao/{disciplinaId}/x");
            var respondida = await client.Http.PostAsync("/aplicacao", new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["QuestaoId"] = "1",
                ["AlternativaEscolhidaId"] = "1",
                ["AvaliacaoId"] = SaedFactory.AvaliacaoId.ToString(),
                ["AlunoId"] = AlunoConclusao.ToString(),
                ["__RequestVerificationToken"] = SaedClient.GetAntiforgeryToken(questao),
            }));
            Assert.Equal(HttpStatusCode.Redirect, respondida.StatusCode);

            var concluir = await client.Http.PostAsync("/aplicador/dashboard", new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["EscolaId"] = "0",
                ["__RequestVerificationToken"] = SaedClient.GetAntiforgeryToken(painel),
            }));

            Assert.Equal(HttpStatusCode.Redirect, concluir.StatusCode);
            Assert.Equal("/aluno", concluir.Headers.Location?.OriginalString);
            Assert.Contains("Pode entregar o dispositivo ao aplicador.", WebUtility.HtmlDecode(await client.Http.GetStringAsync("/aluno")));
            Assert.Equal(0L, await LerAsync<long>($@"SELECT count(*) FROM ""CodigosAcesso"" WHERE ""AlunoId"" = {AlunoConclusao}"));
            Assert.Equal(1L, await LerAsync<long>($@"SELECT count(*) FROM ""RespostaAlunos"" WHERE ""AlunoId"" = {AlunoConclusao} AND ""AvaliacaoId"" = 1"));

            // Sessão encerrada: o painel pede login de novo.
            var depois = await client.Http.GetAsync("/aplicador/dashboard");
            Assert.Equal(HttpStatusCode.Redirect, depois.StatusCode);
            Assert.StartsWith("/?", depois.Headers.Location?.OriginalString.Replace("https://localhost", ""));
        }

        [Fact]
        public async Task Aplicador_gera_o_codigo_na_tela_e_o_aluno_entra_com_ele()
        {
            await PrepararAsync();
            var client = await _factory.CreateSaedClient().LoggedInAsync(SaedFactory.AplicadorEmail, SaedFactory.Senha);
            var avaliacoes = await client.Http.GetStringAsync("/avaliacoes");
            await client.Http.PostAsync("/avaliacoes", new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["id"] = SaedFactory.AvaliacaoId.ToString(),
                ["__RequestVerificationToken"] = SaedClient.GetAntiforgeryToken(avaliacoes),
            }));

            var escolaId = await LerAsync<int>(@"SELECT ""EscolaId"" FROM ""Salas"" WHERE ""Id"" = 1");
            var tela = await client.Http.GetStringAsync($"/aplicador/codigosacesso?escolaId={escolaId}&etapaId=8&turmaId=1");
            Assert.Contains("Aluno de Teste", tela);

            HttpResponseMessage Gerar(string horas) => client.Http.PostAsync("/aplicador/codigosacesso/gerar", new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["escolaId"] = escolaId.ToString(),
                ["etapaId"] = "8",
                ["turmaId"] = "1",
                ["horas"] = horas,
                ["alunoId"] = AlunoDoAplicador.ToString(),
                ["__RequestVerificationToken"] = SaedClient.GetAntiforgeryToken(tela),
            })).GetAwaiter().GetResult();

            Assert.Equal(HttpStatusCode.BadRequest, Gerar("1000").StatusCode);

            var gerado = Gerar("2");
            Assert.Equal(HttpStatusCode.OK, gerado.StatusCode);
            Assert.True(gerado.Headers.CacheControl?.NoStore);
            var html = await gerado.Content.ReadAsStringAsync();
            var codigo = Regex.Match(html, @"Código: </span>([A-Z0-9]{6})</p>").Groups[1].Value;
            Assert.Equal(6, codigo.Length);
            Assert.Contains("Outro Aluno Seis", html);

            // O código vale para o aluno certo e só para ele.
            Assert.Equal(HttpStatusCode.OK, (await _factory.CreateSaedClient().LoginDoAlunoAsync(SaedFactory.AlunoCpf, codigo)).StatusCode);
            var login = await _factory.CreateSaedClient().LoginDoAlunoAsync("98765432100", codigo);
            Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);
            Assert.Equal($"/aplicador/selecao/{AlunoDoAplicador}", login.Headers.Location?.OriginalString);
        }

        [Fact]
        public async Task Excluir_aluno_remove_a_conta_e_os_codigos()
        {
            await PrepararAsync();
            var codigo = await _factory.GerarCodigoAsync(alunoId: AlunoExcluido);
            await _factory.CreateSaedClient().AlunoLoggedInAsync("12345678909", codigo); // cria a conta
            var admin = await _factory.CreateSaedClient().LoggedInAsync(SaedFactory.AdminEmail, SaedFactory.Senha);

            var pagina = await admin.Http.GetStringAsync($"/administrador/alunos/delete/{AlunoExcluido}");
            var resposta = await admin.Http.PostAsync($"/administrador/alunos/delete/{AlunoExcluido}", new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = SaedClient.GetAntiforgeryToken(pagina),
            }));

            Assert.Equal(HttpStatusCode.Redirect, resposta.StatusCode);
            Assert.Equal(0L, await LerAsync<long>($@"SELECT count(*) FROM ""Alunos"" WHERE ""Id"" = {AlunoExcluido}"));
            Assert.Equal(0L, await LerAsync<long>(@"SELECT count(*) FROM ""AspNetUsers"" WHERE ""UserName"" = '12345678909'"));
            Assert.Equal(0L, await LerAsync<long>($@"SELECT count(*) FROM ""CodigosAcesso"" WHERE ""AlunoId"" = {AlunoExcluido}"));
        }

        [Fact]
        public async Task Excluir_aluno_sem_cpf_funciona()
        {
            await PrepararAsync();
            await ExecutarAsync(@"INSERT INTO ""Alunos"" (""Id"",""TurmaId"",""Nome"",""Nascimento"",""CreatedDate"",""UpdatedDate"")
                                  VALUES (7, 1, 'Aluno Sem CPF', DATE '2014-05-01', now(), now()) ON CONFLICT DO NOTHING");
            var admin = await _factory.CreateSaedClient().LoggedInAsync(SaedFactory.AdminEmail, SaedFactory.Senha);

            var pagina = await admin.Http.GetStringAsync("/administrador/alunos/delete/7");
            var resposta = await admin.Http.PostAsync("/administrador/alunos/delete/7", new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = SaedClient.GetAntiforgeryToken(pagina),
            }));

            Assert.Equal(HttpStatusCode.Redirect, resposta.StatusCode);
            Assert.Equal(0L, await LerAsync<long>(@"SELECT count(*) FROM ""Alunos"" WHERE ""Id"" = 7"));
        }

        // Negado pela permissão (vai para a página de acesso negado) ou pela sessão de aluno (403).
        private static void AssertNegado(HttpResponseMessage resposta)
        {
            if (resposta.StatusCode == HttpStatusCode.Forbidden)
            {
                return;
            }

            Assert.Equal(HttpStatusCode.Redirect, resposta.StatusCode);
            Assert.Contains("accessdenied", resposta.Headers.Location?.OriginalString.ToLowerInvariant());
        }

        private static async Task AssertRedirecionaAsync(SaedClient client, string url, string destino)
        {
            var resposta = await client.Http.GetAsync(url);
            Assert.Equal(HttpStatusCode.Redirect, resposta.StatusCode);
            Assert.Equal(destino, resposta.Headers.Location?.OriginalString);
        }

        private async Task<HttpResponseMessage> EscolherAlunoAsync(SaedClient client, string selecao, int alunoId)
        {
            var escolaId = await LerAsync<int>(@"SELECT ""EscolaId"" FROM ""Salas"" WHERE ""Id"" = 1");
            return await client.Http.PostAsync("/aplicador/selecao", new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["EscolaId"] = escolaId.ToString(),
                ["EtapaId"] = "8",
                ["TurmaId"] = "1",
                ["AlunoId"] = alunoId.ToString(),
                ["__RequestVerificationToken"] = SaedClient.GetAntiforgeryToken(selecao),
            }));
        }

        // Questão 1 na avaliação 1, a etapa da turma de teste na avaliação e os alunos extras.
        private async Task PrepararAsync()
        {
            _factory.CreateSaedClient(); // sobe o servidor: migrations e dados de teste
            await ExecutarAsync(@"
                INSERT INTO ""AvaliacaoQuestao"" (""AvaliacoesId"",""QuestoesId"",""CreatedDate"",""UpdatedDate"")
                    VALUES (1, 1, now(), now()) ON CONFLICT DO NOTHING;
                INSERT INTO ""AvaliacaoDisciplinasEtapas"" (""AvaliacaoId"",""DisciplinaId"",""EtapaId"",""CreatedDate"",""UpdatedDate"")
                    SELECT 1, t.""DisciplinaId"", 8, now(), now() FROM ""Questoes"" q
                    JOIN ""Descritores"" d ON d.""Id"" = q.""DescritorId"" JOIN ""Temas"" t ON t.""Id"" = d.""TemaId""
                    WHERE q.""Id"" = 1 ON CONFLICT DO NOTHING;
                INSERT INTO ""Alunos"" (""Id"",""TurmaId"",""Nome"",""Nascimento"",""Cpf_Codigo"",""Cpf_CreatedDate"",""Cpf_UpdatedDate"",""CreatedDate"",""UpdatedDate"")
                    VALUES (3, 1, 'Outro Aluno Tres', DATE '2014-03-01', '111.444.777-35', now(), now(), now(), now()),
                           (4, 1, 'Outro Aluno Quatro', DATE '2014-03-01', '390.533.447-05', now(), now(), now(), now()),
                           (5, 1, 'Outro Aluno Cinco', DATE '2014-03-01', '123.456.789-09', now(), now(), now(), now()),
                           (6, 1, 'Outro Aluno Seis', DATE '2014-03-01', '987.654.321-00', now(), now(), now(), now())
                    ON CONFLICT DO NOTHING;");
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
            var valor = await comando.ExecuteScalarAsync();
            return valor is DBNull or null ? default! : (T)valor;
        }
    }
}
