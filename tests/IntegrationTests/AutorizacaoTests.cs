using System.Net;
using System.Threading.Tasks;
using Xunit;

namespace SAED.IntegrationTests
{
    // Regressão da Fase 0: qualquer usuário logado (inclusive aluno) abria as telas de
    // cadastro do administrador porque os controllers não tinham [Authorize] por permissão.
    public class AutorizacaoTests : IClassFixture<SaedFactory>
    {
        private readonly SaedFactory _factory;

        public AutorizacaoTests(SaedFactory factory)
        {
            _factory = factory;
        }

        public static TheoryData<string> TelasDoAdministrador => new()
        {
            "/administrador/alunos",
            "/administrador/alunos/create",
            "/administrador/alunos/edit/1",
            "/administrador/turmas",
            "/administrador/turmas/create",
            "/administrador/salas",
            "/administrador/salas/create",
            "/administrador/avaliacaodisciplinasetapas",
            "/administrador/usuarios",
            "/administrador/questoes",
            "/administrador/relatorios",
        };

        [Theory]
        [MemberData(nameof(TelasDoAdministrador))]
        public async Task Anonimo_e_redirecionado_para_o_login(string url)
        {
            var client = _factory.CreateSaedClient();

            var response = await client.Http.GetAsync(url);

            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            var location = response.Headers.Location;
            Assert.NotNull(location);
            Assert.Equal("/", location.IsAbsoluteUri ? location.AbsolutePath : location.OriginalString.Split('?')[0]);
            Assert.Contains("ReturnUrl=", location.OriginalString, System.StringComparison.OrdinalIgnoreCase);
        }

        [Theory]
        [MemberData(nameof(TelasDoAdministrador))]
        public async Task Aluno_nao_acessa_telas_do_administrador(string url)
        {
            var client = await _factory.CreateSaedClient().LoggedInAsync(SaedFactory.AlunoCpf, SaedFactory.Senha);

            var response = await client.Http.GetAsync(url);

            AssertAcessoNegado(response);
        }

        [Theory]
        [MemberData(nameof(TelasDoAdministrador))]
        public async Task Aplicador_nao_acessa_telas_do_administrador(string url)
        {
            var client = await _factory.CreateSaedClient().LoggedInAsync(SaedFactory.AplicadorEmail, SaedFactory.Senha);

            var response = await client.Http.GetAsync(url);

            AssertAcessoNegado(response);
        }

        [Theory]
        [InlineData("/administrador/alunos")]
        [InlineData("/administrador/alunos/create")]
        [InlineData("/administrador/turmas")]
        [InlineData("/administrador/salas")]
        [InlineData("/administrador/relatorios")]
        public async Task Administrador_acessa_telas_do_administrador(string url)
        {
            var client = await _factory.CreateSaedClient().LoggedInAsync(SaedFactory.AdminEmail, SaedFactory.Senha);

            var response = await client.Http.GetAsync(url);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        // Gerenciar usuários e grupos é exclusivo do Superuser (RolesExtensions).
        [Theory]
        [InlineData("/administrador/usuarios")]
        [InlineData("/administrador/usuarios/create")]
        [InlineData("/administrador/grupos")]
        public async Task Administrador_nao_gerencia_usuarios_nem_grupos(string url)
        {
            var client = await _factory.CreateSaedClient().LoggedInAsync(SaedFactory.AdminEmail, SaedFactory.Senha);

            var response = await client.Http.GetAsync(url);

            AssertAcessoNegado(response);
        }

        [Fact]
        public async Task Login_com_senha_errada_nao_autentica()
        {
            var client = _factory.CreateSaedClient();

            var response = await client.LoginAsync(SaedFactory.AdminEmail, "senha-errada");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode); // volta para o formulário
            Assert.Equal(HttpStatusCode.Redirect, (await client.Http.GetAsync("/administrador/alunos")).StatusCode);
        }

        [Fact]
        public async Task Post_sem_token_antiforgery_e_rejeitado()
        {
            var client = await _factory.CreateSaedClient().LoggedInAsync(SaedFactory.AdminEmail, SaedFactory.Senha);

            var response = await client.Http.PostAsync("/avaliacoes", new System.Net.Http.FormUrlEncodedContent(
                new System.Collections.Generic.Dictionary<string, string> { ["id"] = "1" }));

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        private static void AssertAcessoNegado(System.Net.Http.HttpResponseMessage response)
        {
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            Assert.Contains("accessdenied", response.Headers.Location?.OriginalString.ToLowerInvariant());
        }
    }
}
