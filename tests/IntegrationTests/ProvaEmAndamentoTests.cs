using Npgsql;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using Xunit;

namespace SAED.IntegrationTests
{
    // Cada resposta vai para o banco na hora: uma sessão nova (outro navegador, servidor reiniciado)
    // retoma a prova, e concluir passa as respostas para RespostaAlunos uma única vez.
    // Esta classe tem banco próprio, então pode concluir a avaliação 1 do aluno de teste.
    public class ProvaEmAndamentoTests : IClassFixture<SaedFactory>
    {
        private const int QuestaoId = 1;
        private const int AlternativaErrada = 2;

        private readonly SaedFactory _factory;

        public ProvaEmAndamentoTests(SaedFactory factory)
        {
            _factory = factory;
        }

        [Fact]
        public async Task Resposta_fica_no_banco_e_a_prova_e_retomada_e_concluida_uma_vez()
        {
            _factory.CreateSaedClient(); // sobe o servidor: migrations e dados de teste
            await ExecutarAsync(@"INSERT INTO ""AvaliacaoQuestao"" (""AvaliacoesId"",""QuestoesId"",""CreatedDate"",""UpdatedDate"")
                                  VALUES (1, 1, now(), now()) ON CONFLICT DO NOTHING");

            // Primeira sessão: responde e não conclui.
            var primeira = await AbrirProvaAsync();
            var painel = await primeira.Http.GetStringAsync("/aplicador/dashboard");
            Assert.Contains("0 de 1 questões respondidas", painel);

            var disciplinaId = await LerAsync<int>(@"SELECT t.""DisciplinaId"" FROM ""Questoes"" q
                JOIN ""Descritores"" d ON d.""Id"" = q.""DescritorId"" JOIN ""Temas"" t ON t.""Id"" = d.""TemaId"" WHERE q.""Id"" = 1");
            var questao = await primeira.Http.GetStringAsync($"/aplicacao/{disciplinaId}/x");

            var resposta = await ResponderAsync(primeira, questao, AlternativaErrada);
            Assert.Equal(HttpStatusCode.Redirect, resposta.StatusCode);
            Assert.Equal(AlternativaErrada, await LerAsync<int>(@"SELECT ""AlternativaId"" FROM ""RespostasEmAndamento"" WHERE ""AlunoId"" = 1 AND ""AvaliacaoId"" = 1 AND ""QuestaoId"" = 1"));
            Assert.Equal(0L, await LerAsync<long>(@"SELECT count(*) FROM ""RespostaAlunos"" WHERE ""AvaliacaoId"" = 1"));

            // Segunda sessão, como depois de um reinício: a resposta continua lá.
            var segunda = await AbrirProvaAsync();
            Assert.Contains("1 de 1 questões respondidas", await segunda.Http.GetStringAsync("/aplicador/dashboard"));
            var retomada = await segunda.Http.GetStringAsync($"/aplicacao/{disciplinaId}/x");
            Assert.Matches(@"value=""2""[^>]*checked|checked[^>]*value=""2""", retomada);

            // A lista de alunos da seleção marca a prova em andamento.
            Assert.Contains("(prova em andamento)", await segunda.Http.GetStringAsync("/api/v1/alunos?turmaId=1"));

            // Concluir: as respostas viram definitivas e saem da tabela provisória.
            var concluir = await ConcluirAsync(segunda);
            Assert.Equal(HttpStatusCode.Redirect, concluir.StatusCode);
            Assert.Equal("/avaliacoes", concluir.Headers.Location?.OriginalString);
            Assert.Equal(1L, await LerAsync<long>(@"SELECT count(*) FROM ""RespostaAlunos"" WHERE ""AvaliacaoId"" = 1 AND ""AlunoId"" = 1 AND ""AlternativaId"" = 2"));
            Assert.Contains("Prova de Aluno de Teste concluída: 1 de 1 questões respondidas.",
                WebUtility.HtmlDecode(await segunda.Http.GetStringAsync("/avaliacoes")));
            Assert.Equal(0L, await LerAsync<long>(@"SELECT count(*) FROM ""RespostasEmAndamento"""));

            // A primeira sessão, ainda aberta, tenta concluir de novo: nada muda.
            var repetido = await ConcluirAsync(primeira);
            Assert.Equal(HttpStatusCode.Redirect, repetido.StatusCode);
            Assert.Equal(1L, await LerAsync<long>(@"SELECT count(*) FROM ""RespostaAlunos"" WHERE ""AvaliacaoId"" = 1"));
        }

        [Fact]
        public async Task Alternativa_de_outra_questao_e_recusada()
        {
            _factory.CreateSaedClient();
            await ExecutarAsync(@"INSERT INTO ""AvaliacaoQuestao"" (""AvaliacoesId"",""QuestoesId"",""CreatedDate"",""UpdatedDate"")
                                  VALUES (1, 1, now(), now()) ON CONFLICT DO NOTHING;
                                  INSERT INTO ""Alunos"" (""Id"",""TurmaId"",""Nome"",""Nascimento"",""CreatedDate"",""UpdatedDate"")
                                  VALUES (2, 1, 'Outro aluno', DATE '2014-05-01', now(), now()) ON CONFLICT DO NOTHING");
            var client = await AbrirProvaAsync(alunoId: 2);
            await client.Http.GetStringAsync("/aplicador/dashboard");
            var disciplinaId = await LerAsync<int>(@"SELECT t.""DisciplinaId"" FROM ""Questoes"" q
                JOIN ""Descritores"" d ON d.""Id"" = q.""DescritorId"" JOIN ""Temas"" t ON t.""Id"" = d.""TemaId"" WHERE q.""Id"" = 1");
            var questao = await client.Http.GetStringAsync($"/aplicacao/{disciplinaId}/x");

            var resposta = await ResponderAsync(client, questao, 999);

            Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        }

        private async Task<SaedClient> AbrirProvaAsync(int alunoId = 1)
        {
            var client = await _factory.CreateSaedClient().LoggedInAsync(SaedFactory.AplicadorEmail, SaedFactory.Senha);

            var avaliacoes = await client.Http.GetStringAsync("/avaliacoes");
            var escolhida = await client.Http.PostAsync("/avaliacoes", new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["id"] = SaedFactory.AvaliacaoId.ToString(),
                ["__RequestVerificationToken"] = SaedClient.GetAntiforgeryToken(avaliacoes),
            }));
            Assert.Equal(HttpStatusCode.Redirect, escolhida.StatusCode);

            var selecao = await client.Http.GetStringAsync("/aplicador/selecao");
            var escolaId = await LerAsync<int>(@"SELECT ""EscolaId"" FROM ""Salas"" WHERE ""Id"" = 1");
            var aluno = await client.Http.PostAsync("/aplicador/selecao", new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["EscolaId"] = escolaId.ToString(),
                ["EtapaId"] = "8",
                ["TurmaId"] = "1",
                ["AlunoId"] = alunoId.ToString(),
                ["__RequestVerificationToken"] = SaedClient.GetAntiforgeryToken(selecao),
            }));
            Assert.Equal(HttpStatusCode.Redirect, aluno.StatusCode);

            return client;
        }

        private static Task<HttpResponseMessage> ResponderAsync(SaedClient client, string pagina, int alternativaId) =>
            client.Http.PostAsync("/aplicacao", new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["QuestaoId"] = QuestaoId.ToString(),
                ["AlternativaEscolhidaId"] = alternativaId.ToString(),
                ["AvaliacaoId"] = SaedFactory.AvaliacaoId.ToString(),
                ["AlunoId"] = "1",
                ["__RequestVerificationToken"] = SaedClient.GetAntiforgeryToken(pagina),
            }));

        private static async Task<HttpResponseMessage> ConcluirAsync(SaedClient client)
        {
            var painel = await client.Http.GetAsync("/aplicador/dashboard");
            var html = await painel.Content.ReadAsStringAsync();
            var token = SaedClient.TryGetAntiforgeryToken(html) ?? SaedClient.GetAntiforgeryToken(await client.Http.GetStringAsync("/avaliacoes"));
            return await client.Http.PostAsync("/aplicador/dashboard", new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["EscolaId"] = "0",
                ["__RequestVerificationToken"] = token,
            }));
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
