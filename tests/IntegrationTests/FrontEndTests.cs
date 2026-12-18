using Npgsql;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Xunit;

namespace SAED.IntegrationTests
{
    // O JavaScript fica todo em wwwroot/dist (Assets/js): as páginas não podem ter script inline,
    // senão a Content-Security-Policy sem 'unsafe-inline' quebra a tela em produção.
    public class FrontEndTests : IClassFixture<SaedFactory>
    {
        private static readonly Regex ScriptInline = new(@"<script(?![^>]*\bsrc=)(?![^>]*type=""application/json"")[^>]*>", RegexOptions.IgnoreCase);
        private static readonly Regex AtributoDeEvento = new(@"<[a-z][^>]*\son[a-z]+\s*=", RegexOptions.IgnoreCase);
        private static readonly Regex RecursoExterno = new(@"<(script|link)[^>]*(src|href)=""(https?:)?//", RegexOptions.IgnoreCase);

        private readonly SaedFactory _factory;

        public FrontEndTests(SaedFactory factory)
        {
            _factory = factory;
        }

        [Fact]
        public async Task Politica_de_seguranca_so_aceita_scripts_do_proprio_site()
        {
            var response = await _factory.CreateSaedClient().Http.GetAsync("/");
            var csp = string.Join(";", response.Headers.GetValues("Content-Security-Policy"));

            Assert.Contains("script-src 'self';", csp);
            Assert.DoesNotContain("unsafe-eval", csp);
            Assert.DoesNotContain("https://", csp);
        }

        public static IEnumerable<object[]> PaginasDoAdministrador => new[]
        {
            new object[] { "/avaliacoes" },
            new object[] { "/administrador/dashboard" },
            new object[] { "/administrador/alunos" },
            new object[] { "/administrador/alunos/create" },
            new object[] { "/administrador/salas" },
            new object[] { "/administrador/salas/edit/1" },
            new object[] { "/administrador/turmas" },
            new object[] { "/administrador/turmas/create" },
            new object[] { "/administrador/turmas/edit/1" },
            new object[] { "/administrador/descritores" },
            new object[] { "/administrador/descritores/create" },
            new object[] { "/administrador/questoes" },
            new object[] { "/administrador/questoes/create" },
            new object[] { "/administrador/questoes/edit/1" },
            new object[] { "/administrador/avaliacaodisciplinasetapas" },
            new object[] { "/administrador/relatorios" },
            new object[] { "/administrador/relatorios/r105" },
        };

        [Fact]
        public async Task Login_nao_tem_script_inline()
        {
            var html = await _factory.CreateSaedClient().Http.GetStringAsync("/");

            AssertSemScriptInline("/", html);
        }

        [Theory]
        [MemberData(nameof(PaginasDoAdministrador))]
        public async Task Paginas_do_administrador_nao_tem_script_inline(string url)
        {
            var client = await _factory.CreateSaedClient().LoggedInAsync(SaedFactory.AdminEmail, SaedFactory.Senha);
            await SelecionarAvaliacaoAsync(client, SaedFactory.AvaliacaoRespondidaId);

            var response = await client.Http.GetAsync(url);
            var html = await response.Content.ReadAsStringAsync();

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            AssertSemScriptInline(url, html);
        }

        [Fact]
        public async Task Selecao_do_aplicador_nao_tem_script_inline()
        {
            var client = await _factory.CreateSaedClient().LoggedInAsync(SaedFactory.AplicadorEmail, SaedFactory.Senha);
            await SelecionarAvaliacaoAsync(client, SaedFactory.AvaliacaoId);

            var response = await client.Http.GetAsync("/aplicador/selecao");
            var html = await response.Content.ReadAsStringAsync();

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            AssertSemScriptInline("/aplicador/selecao", html);
            Assert.Contains("data-cascata-url=\"/api/v1/etapas?escolaId={valor}\"", html);
        }

        [Fact]
        public async Task Sair_e_um_botao_que_envia_post()
        {
            var client = await _factory.CreateSaedClient().LoggedInAsync(SaedFactory.AdminEmail, SaedFactory.Senha);

            var html = await client.Http.GetStringAsync("/avaliacoes");

            Assert.Matches(@"<form id=""form-sair""[^>]*method=""post""", html);
            Assert.Contains(@"<button type=""submit"" form=""form-sair""", html);
        }

        // UseRequestLocalization com pt-BR: "12,5" é doze e meio (sem ela, a vírgula era
        // separador de milhar e o valor virava 125).
        [Fact]
        public async Task Numero_decimal_usa_virgula()
        {
            var client = await _factory.CreateSaedClient().LoggedInAsync(SaedFactory.AdminEmail, SaedFactory.Senha);
            var pagina = await client.Http.GetStringAsync("/administrador/salas/edit/1");
            var escolaId = Regex.Match(pagina, @"<option selected=""selected"" value=""(\d+)""").Groups[1].Value;

            var response = await client.Http.PostAsync("/administrador/salas/edit/1", new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["Id"] = "1",
                ["EscolaId"] = escolaId,
                ["Nome"] = "Sala de teste",
                ["Capacidade"] = "30",
                ["Area"] = "12,5",
                ["__RequestVerificationToken"] = SaedClient.GetAntiforgeryToken(pagina),
            }));
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);

            await using (var conexao = new NpgsqlConnection(_factory.ConnectionString))
            {
                await conexao.OpenAsync();
                await using var comando = new NpgsqlCommand(@"SELECT ""Area"" FROM ""Salas"" WHERE ""Id"" = 1", conexao);
                Assert.Equal(12.5, (double)(await comando.ExecuteScalarAsync())!);
            }

            var edicao = await client.Http.GetStringAsync("/administrador/salas/edit/1");
            Assert.Matches(@"id=""Area""[^>]*value=""12,5""|value=""12,5""[^>]*id=""Area""", edicao);
        }

        private static void AssertSemScriptInline(string url, string html)
        {
            Assert.False(ScriptInline.IsMatch(html), $"{url} tem <script> inline: {ScriptInline.Match(html).Value}");
            Assert.False(AtributoDeEvento.IsMatch(html), $"{url} tem atributo de evento: {AtributoDeEvento.Match(html).Value}");
            Assert.DoesNotContain("javascript:", html);
            Assert.False(RecursoExterno.IsMatch(html), $"{url} carrega recurso externo: {RecursoExterno.Match(html).Value}");
        }

        private static async Task SelecionarAvaliacaoAsync(SaedClient client, int avaliacaoId)
        {
            var page = await client.Http.GetStringAsync("/avaliacoes");
            var response = await client.Http.PostAsync("/avaliacoes", new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["id"] = avaliacaoId.ToString(),
                ["__RequestVerificationToken"] = SaedClient.GetAntiforgeryToken(page),
            }));
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        }
    }
}
