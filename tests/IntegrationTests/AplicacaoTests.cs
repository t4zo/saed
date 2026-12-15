using System.Net;
using System.Threading.Tasks;
using Xunit;

namespace SAED.IntegrationTests
{
    public class AplicacaoTests : IClassFixture<SaedFactory>
    {
        private readonly SaedFactory _factory;

        public AplicacaoTests(SaedFactory factory)
        {
            _factory = factory;
        }

        [Theory]
        [InlineData("/health/live")]
        [InlineData("/health/ready")]
        [InlineData("/health")]
        public async Task Health_checks_respondem(string url)
        {
            var response = await _factory.CreateSaedClient().Http.GetAsync(url);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
        }

        [Fact]
        public async Task Rota_inexistente_mostra_pagina_404_em_portugues()
        {
            var response = await _factory.CreateSaedClient().Http.GetAsync("/nao-existe");

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.Contains("lang=\"pt-BR\"", await response.Content.ReadAsStringAsync());
        }

        [Fact]
        public async Task Respostas_tem_cabecalhos_de_seguranca()
        {
            var response = await _factory.CreateSaedClient().Http.GetAsync("/");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.True(response.Headers.Contains("Content-Security-Policy"));
            Assert.True(response.Headers.Contains("X-Content-Type-Options"));
        }

        // Sessão expirada ou link aberto direto: antes era NullReferenceException (500).
        [Theory]
        [InlineData("/administrador/relatorios/r100")]
        [InlineData("/administrador/relatorios/r106")]
        [InlineData("/administrador/relatorios/r305")]
        public async Task Relatorio_sem_avaliacao_selecionada_volta_para_a_selecao(string url)
        {
            var client = await _factory.CreateSaedClient().LoggedInAsync(SaedFactory.AdminEmail, SaedFactory.Senha);

            var response = await client.Http.GetAsync(url);

            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            Assert.Equal("/avaliacoes", response.Headers.Location?.OriginalString);
        }

        [Theory]
        [InlineData("/aplicador/selecao", "/avaliacoes")]
        [InlineData("/aplicador/dashboard", "/avaliacoes")]
        public async Task Aplicador_sem_avaliacao_selecionada_volta_para_a_selecao(string url, string destino)
        {
            var client = await _factory.CreateSaedClient().LoggedInAsync(SaedFactory.AplicadorEmail, SaedFactory.Senha);

            var response = await client.Http.GetAsync(url);

            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            Assert.Equal(destino, response.Headers.Location?.OriginalString);
        }

        [Fact]
        public async Task Api_sem_avaliacao_selecionada_responde_409()
        {
            var client = await _factory.CreateSaedClient().LoggedInAsync(SaedFactory.AplicadorEmail, SaedFactory.Senha);

            var response = await client.Http.GetAsync("/api/v1/etapas?escolaId=1");

            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        }

        [Fact]
        public async Task Escolher_avaliacao_inexistente_nao_quebra()
        {
            var client = await _factory.CreateSaedClient().LoggedInAsync(SaedFactory.AdminEmail, SaedFactory.Senha);
            var page = await client.Http.GetStringAsync("/avaliacoes");

            var response = await client.Http.PostAsync("/avaliacoes", new System.Net.Http.FormUrlEncodedContent(
                new System.Collections.Generic.Dictionary<string, string>
                {
                    ["id"] = "999999",
                    ["__RequestVerificationToken"] = SaedClient.GetAntiforgeryToken(page),
                }));

            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            Assert.Equal(HttpStatusCode.Redirect, (await client.Http.GetAsync("/administrador/relatorios/r100")).StatusCode);
        }

        public static TheoryData<string> Relatorios => new()
        {
            "r100", "r101", "r102", "r103", "r104", "r105", "r106",
            "r200", "r201", "r202", "r203", "r204", "r205",
            "r300", "r301", "r302", "r303", "r304", "r305",
        };

        // Avaliação ainda sem respostas: os relatórios devem abrir vazios, não dar erro 500.
        [Theory]
        [MemberData(nameof(Relatorios))]
        public async Task Relatorio_de_avaliacao_sem_respostas_abre(string relatorio)
        {
            var client = await _factory.CreateSaedClient().LoggedInAsync(SaedFactory.AdminEmail, SaedFactory.Senha);
            await SelecionarAvaliacaoAsync(client, SaedFactory.AvaliacaoId);

            var response = await client.Http.GetAsync($"/administrador/relatorios/{relatorio}");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        [Theory]
        [MemberData(nameof(Relatorios))]
        public async Task Relatorio_de_avaliacao_com_respostas_abre(string relatorio)
        {
            var client = await _factory.CreateSaedClient().LoggedInAsync(SaedFactory.AdminEmail, SaedFactory.Senha);
            await SelecionarAvaliacaoAsync(client, SaedFactory.AvaliacaoRespondidaId);

            var response = await client.Http.GetAsync($"/administrador/relatorios/{relatorio}");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        [Fact]
        public async Task Relatorio_mostra_taxa_de_acerto_do_aluno()
        {
            var client = await _factory.CreateSaedClient().LoggedInAsync(SaedFactory.AdminEmail, SaedFactory.Senha);
            await SelecionarAvaliacaoAsync(client, SaedFactory.AvaliacaoRespondidaId);

            var html = await client.Http.GetStringAsync("/administrador/relatorios/r106");

            Assert.Contains("Aluno de Teste", html);
            Assert.Contains("<span>100%</span>", html);
        }

        // O aluno entra com o CPF; a avaliação que ele já respondeu não aparece na lista.
        [Fact]
        public async Task Aluno_nao_ve_avaliacao_que_ja_respondeu()
        {
            var client = await _factory.CreateSaedClient().LoggedInAsync(SaedFactory.AlunoCpf, SaedFactory.Senha);

            var html = await client.Http.GetStringAsync("/avaliacoes");

            Assert.Contains("TESTE.1", html);
            Assert.DoesNotContain("TESTE.2", html);
        }

        [Fact]
        public async Task Administrador_ve_todas_as_avaliacoes()
        {
            var client = await _factory.CreateSaedClient().LoggedInAsync(SaedFactory.AdminEmail, SaedFactory.Senha);

            var html = await client.Http.GetStringAsync("/avaliacoes");

            Assert.Contains("TESTE.1", html);
            Assert.Contains("TESTE.2", html);
        }

        [Theory]
        [InlineData("/administrador/dashboard")]
        [InlineData("/administrador/questoes")]
        [InlineData("/administrador/avaliacaodisciplinasetapas")]
        public async Task Telas_do_administrador_sem_avaliacao_selecionada_voltam_para_a_selecao(string url)
        {
            var client = await _factory.CreateSaedClient().LoggedInAsync(SaedFactory.AdminEmail, SaedFactory.Senha);

            var response = await client.Http.GetAsync(url);

            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            Assert.Equal("/avaliacoes", response.Headers.Location?.OriginalString);
        }

        private static async Task SelecionarAvaliacaoAsync(SaedClient client, int avaliacaoId)
        {
            var page = await client.Http.GetStringAsync("/avaliacoes");
            var response = await client.Http.PostAsync("/avaliacoes", new System.Net.Http.FormUrlEncodedContent(
                new System.Collections.Generic.Dictionary<string, string>
                {
                    ["id"] = avaliacaoId.ToString(),
                    ["__RequestVerificationToken"] = SaedClient.GetAntiforgeryToken(page),
                }));
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        }
    }
}
