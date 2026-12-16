using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using Xunit;

namespace SAED.IntegrationTests
{
    // Na área administrativa a avaliação vai no endereço: cada aba pode ficar numa avaliação.
    public class AvaliacaoNaUrlTests : IClassFixture<SaedFactory>
    {
        private readonly SaedFactory _factory;

        public AvaliacaoNaUrlTests(SaedFactory factory)
        {
            _factory = factory;
        }

        [Fact]
        public async Task Escolher_a_avaliacao_leva_ao_painel_com_ela_no_endereco()
        {
            var admin = await _factory.CreateSaedClient().LoggedInAsync(SaedFactory.AdminEmail, SaedFactory.Senha);

            var resposta = await EscolherAsync(admin, SaedFactory.AvaliacaoId);

            Assert.Equal(HttpStatusCode.Redirect, resposta.StatusCode);
            Assert.Equal($"/administrador/avaliacao/{SaedFactory.AvaliacaoId}", resposta.Headers.Location?.OriginalString);
        }

        [Fact]
        public async Task Endereco_vale_mais_que_a_sessao_e_os_links_mantem_a_avaliacao()
        {
            var admin = await _factory.CreateSaedClient().LoggedInAsync(SaedFactory.AdminEmail, SaedFactory.Senha);
            await EscolherAsync(admin, 1);

            // Outra aba, na avaliação 2, enquanto a sessão guarda a 1.
            var html = await admin.Http.GetStringAsync("/administrador/avaliacao/2/questoes");

            Assert.Contains("TESTE.2", html);
            Assert.DoesNotContain(">TESTE.1<", html);
            Assert.Contains("href=\"/administrador/avaliacao/2\"", html);
            Assert.Contains("href=\"/administrador/avaliacao/2/relatorios", html);

            // Sem o id no endereço, continua valendo a escolhida em /avaliacoes.
            Assert.Contains("TESTE.1", await admin.Http.GetStringAsync("/administrador/questoes"));
        }

        [Fact]
        public async Task Link_copiado_abre_sem_escolher_antes()
        {
            var admin = await _factory.CreateSaedClient().LoggedInAsync(SaedFactory.AdminEmail, SaedFactory.Senha);

            var resposta = await admin.Http.GetAsync("/administrador/avaliacao/2/dashboard");

            Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
            Assert.Contains("TESTE.2", await resposta.Content.ReadAsStringAsync());
        }

        [Fact]
        public async Task Avaliacao_inexistente_no_endereco_responde_404()
        {
            var admin = await _factory.CreateSaedClient().LoggedInAsync(SaedFactory.AdminEmail, SaedFactory.Senha);
            await EscolherAsync(admin, 1);

            var resposta = await admin.Http.GetAsync("/administrador/avaliacao/999999/dashboard");

            Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
        }

        private static async Task<HttpResponseMessage> EscolherAsync(SaedClient cliente, int avaliacaoId)
        {
            var pagina = await cliente.Http.GetStringAsync("/avaliacoes");
            return await cliente.Http.PostAsync("/avaliacoes", new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["id"] = avaliacaoId.ToString(),
                ["__RequestVerificationToken"] = SaedClient.GetAntiforgeryToken(pagina),
            }));
        }
    }
}
