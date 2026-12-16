using Npgsql;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;
using Xunit;

namespace SAED.IntegrationTests
{
    // Aplicação sem internet: o pacote da turma e a sincronização das respostas guardadas no aparelho.
    public class OfflineTests : IClassFixture<SaedFactory>
    {
        private readonly SaedFactory _factory;

        public OfflineTests(SaedFactory factory)
        {
            _factory = factory;
        }

        [Fact]
        public async Task Pagina_abre_mesmo_sem_avaliacao_escolhida()
        {
            await PrepararAsync();
            var client = await _factory.CreateSaedClient().LoggedInAsync(SaedFactory.AplicadorEmail, SaedFactory.Senha);

            var html = WebUtility.HtmlDecode(await client.Http.GetStringAsync("/aplicador/offline/"));

            Assert.Contains("Aplicar sem internet", html);
            Assert.Contains("escolha a avaliação", html);
            Assert.DoesNotContain("form-baixar", html);
        }

        [Fact]
        public async Task Pacote_traz_alunos_e_questoes_da_turma_sem_cpf()
        {
            await PrepararAsync();
            var client = await AplicadorComAvaliacaoAsync();

            Assert.Contains("form-baixar", await client.Http.GetStringAsync("/aplicador/offline/"));

            var resposta = await client.Http.GetAsync("/aplicador/offline/pacote?turmaId=1");
            Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
            Assert.True(resposta.Headers.CacheControl?.NoStore);
            var texto = await resposta.Content.ReadAsStringAsync();
            Assert.DoesNotContain("529", texto);

            using var json = JsonDocument.Parse(texto);
            var raiz = json.RootElement;
            Assert.Equal(SaedFactory.AvaliacaoId, raiz.GetProperty("avaliacao").GetProperty("id").GetInt32());
            Assert.Equal("Turma de teste", raiz.GetProperty("turma").GetProperty("nome").GetString());
            var questao = raiz.GetProperty("questoes")[0];
            Assert.Equal(1, questao.GetProperty("id").GetInt32());
            Assert.Equal(2, questao.GetProperty("alternativas").GetArrayLength());
            Assert.Contains(raiz.GetProperty("alunos").EnumerateArray(), a => a.GetProperty("nome").GetString() == "Aluno de Teste");

            Assert.Equal(HttpStatusCode.NotFound, (await client.Http.GetAsync("/aplicador/offline/pacote?turmaId=999")).StatusCode);
        }

        [Fact]
        public async Task Sincronizar_grava_conclui_e_pode_ser_repetido()
        {
            await PrepararAsync();
            await ExecutarAsync(@"INSERT INTO ""Alunos"" (""Id"",""TurmaId"",""Nome"",""Nascimento"",""CreatedDate"",""UpdatedDate"")
                                  VALUES (30, 1, 'Aluno Offline', DATE '2014-05-01', now(), now()) ON CONFLICT DO NOTHING");
            var client = await _factory.CreateSaedClient().LoggedInAsync(SaedFactory.AplicadorEmail, SaedFactory.Senha);

            // Só grava: fica em andamento, como na tela online.
            var gravada = await SincronizarAsync(client, alunoId: 30, alternativaId: 2, concluir: false);
            Assert.Equal(HttpStatusCode.OK, gravada.StatusCode);
            Assert.Equal("gravada", await SituacaoAsync(gravada));
            Assert.Equal(2, await LerAsync<int>(@"SELECT ""AlternativaId"" FROM ""RespostasEmAndamento"" WHERE ""AlunoId"" = 30"));

            // Troca a resposta e conclui.
            var concluida = await SincronizarAsync(client, alunoId: 30, alternativaId: 1, concluir: true);
            Assert.Equal("concluida", await SituacaoAsync(concluida));
            Assert.Equal(1L, await LerAsync<long>(@"SELECT count(*) FROM ""RespostaAlunos"" WHERE ""AlunoId"" = 30 AND ""AvaliacaoId"" = 1 AND ""AlternativaId"" = 1"));
            Assert.Equal(0L, await LerAsync<long>(@"SELECT count(*) FROM ""RespostasEmAndamento"" WHERE ""AlunoId"" = 30"));

            // A conexão caiu antes da resposta chegar e o aparelho reenvia: nada muda.
            var repetida = await SincronizarAsync(client, alunoId: 30, alternativaId: 2, concluir: true);
            Assert.Equal("jaConcluida", await SituacaoAsync(repetida));
            Assert.Equal(1L, await LerAsync<long>(@"SELECT count(*) FROM ""RespostaAlunos"" WHERE ""AlunoId"" = 30"));
        }

        [Fact]
        public async Task Sincronizar_recusa_alternativa_de_outra_questao_aluno_inexistente_e_falta_de_token()
        {
            await PrepararAsync();
            var client = await _factory.CreateSaedClient().LoggedInAsync(SaedFactory.AplicadorEmail, SaedFactory.Senha);

            Assert.Equal(HttpStatusCode.BadRequest, (await SincronizarAsync(client, alunoId: 1, alternativaId: 999, concluir: false)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await SincronizarAsync(client, alunoId: 9999, alternativaId: 1, concluir: false)).StatusCode);

            var semToken = await client.Http.PostAsJsonAsync("/aplicador/offline/sincronizar", new
            {
                avaliacaoId = SaedFactory.AvaliacaoId,
                alunoId = 1,
                respostas = new[] { new { questaoId = 1, alternativaId = 1 } },
                concluir = false,
            });
            Assert.Equal(HttpStatusCode.BadRequest, semToken.StatusCode);
            Assert.Equal(0L, await LerAsync<long>(@"SELECT count(*) FROM ""RespostasEmAndamento"" WHERE ""AlunoId"" = 1"));
        }

        [Fact]
        public async Task Aluno_com_codigo_nao_usa_a_aplicacao_sem_internet()
        {
            await PrepararAsync();
            var aluno = await _factory.CreateAlunoClientAsync();

            Assert.Equal(HttpStatusCode.Forbidden, (await aluno.Http.GetAsync("/aplicador/offline/")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await aluno.Http.GetAsync("/aplicador/offline/pacote?turmaId=1")).StatusCode);
        }

        private async Task<SaedClient> AplicadorComAvaliacaoAsync()
        {
            var client = await _factory.CreateSaedClient().LoggedInAsync(SaedFactory.AplicadorEmail, SaedFactory.Senha);
            var avaliacoes = await client.Http.GetStringAsync("/avaliacoes");
            await client.Http.PostAsync("/avaliacoes", new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["id"] = SaedFactory.AvaliacaoId.ToString(),
                ["__RequestVerificationToken"] = SaedClient.GetAntiforgeryToken(avaliacoes),
            }));
            return client;
        }

        private static async Task<HttpResponseMessage> SincronizarAsync(SaedClient client, int alunoId, int alternativaId, bool concluir)
        {
            var token = await client.Http.GetFromJsonAsync<JsonElement>("/aplicador/offline/token");
            var pedido = new HttpRequestMessage(HttpMethod.Post, "/aplicador/offline/sincronizar")
            {
                Content = JsonContent.Create(new
                {
                    avaliacaoId = SaedFactory.AvaliacaoId,
                    alunoId,
                    respostas = new[] { new { questaoId = 1, alternativaId } },
                    concluir,
                }),
            };
            pedido.Headers.Add("RequestVerificationToken", token.GetProperty("token").GetString());
            return await client.Http.SendAsync(pedido);
        }

        private static async Task<string?> SituacaoAsync(HttpResponseMessage resposta)
        {
            var json = await resposta.Content.ReadFromJsonAsync<JsonElement>();
            return json.GetProperty("situacao").GetString();
        }

        private async Task PrepararAsync()
        {
            _factory.CreateSaedClient();
            await ExecutarAsync(@"
                INSERT INTO ""AvaliacaoQuestao"" (""AvaliacoesId"",""QuestoesId"",""CreatedDate"",""UpdatedDate"")
                    VALUES (1, 1, now(), now()) ON CONFLICT DO NOTHING;
                INSERT INTO ""AvaliacaoDisciplinasEtapas"" (""AvaliacaoId"",""DisciplinaId"",""EtapaId"",""CreatedDate"",""UpdatedDate"")
                    SELECT 1, t.""DisciplinaId"", 8, now(), now() FROM ""Questoes"" q
                    JOIN ""Descritores"" d ON d.""Id"" = q.""DescritorId"" JOIN ""Temas"" t ON t.""Id"" = d.""TemaId""
                    WHERE q.""Id"" = 1 ON CONFLICT DO NOTHING;");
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
