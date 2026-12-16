using Npgsql;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using Xunit;

namespace SAED.IntegrationTests
{
    // Formulários com ids inexistentes ou campos vazios respondem 404 ou voltam à tela, nunca 500.
    public class EntradaInvalidaTests : IClassFixture<SaedFactory>
    {
        private readonly SaedFactory _factory;

        public EntradaInvalidaTests(SaedFactory factory)
        {
            _factory = factory;
        }

        [Fact]
        public async Task Aluno_com_turma_inexistente_responde_404()
        {
            var superuser = await _factory.CreateSaedClient().LoggedInAsync(SaedFactory.SuperuserEmail, SaedFactory.Senha);
            var pagina = await superuser.Http.GetStringAsync("/administrador/alunos/create");

            var resposta = await superuser.Http.PostAsync("/administrador/alunos/create", new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["Nome"] = "Aluno sem turma",
                ["Nascimento"] = "2015-01-01",
                ["TurmaId"] = "999999",
                ["Cpf.Codigo"] = "11144477735",
                ["__RequestVerificationToken"] = SaedClient.GetAntiforgeryToken(pagina),
            }));

            Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
        }

        [Fact]
        public async Task Usuario_sem_senha_volta_ao_formulario()
        {
            var superuser = await _factory.CreateSaedClient().LoggedInAsync(SaedFactory.SuperuserEmail, SaedFactory.Senha);
            var pagina = await superuser.Http.GetStringAsync("/administrador/usuarios/create");

            var resposta = await superuser.Http.PostAsync("/administrador/usuarios/create", new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["Usuario.UserName"] = "sem.senha@saed.local",
                ["Usuario.Email"] = "sem.senha@saed.local",
                ["Password"] = "",
                ["__RequestVerificationToken"] = SaedClient.GetAntiforgeryToken(pagina),
            }));

            Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
            await using var conexao = new NpgsqlConnection(_factory.ConnectionString);
            await conexao.OpenAsync();
            await using var comando = new NpgsqlCommand(@"SELECT count(*) FROM ""AspNetUsers"" WHERE ""UserName"" = 'sem.senha@saed.local'", conexao);
            Assert.Equal(0L, (long)(await comando.ExecuteScalarAsync())!);
        }

        [Theory]
        [InlineData("/administrador/grupos/edit/999999")]
        [InlineData("/api/v1/etapas?escolaId=999999")]
        public async Task Id_inexistente_responde_404(string url)
        {
            var superuser = await _factory.CreateSaedClient().LoggedInAsync(SaedFactory.SuperuserEmail, SaedFactory.Senha);
            await SelecionarAvaliacaoAsync(superuser);

            var resposta = await superuser.Http.GetAsync(url);

            Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
        }

        private static async Task SelecionarAvaliacaoAsync(SaedClient cliente)
        {
            var pagina = await cliente.Http.GetStringAsync("/avaliacoes");
            await cliente.Http.PostAsync("/avaliacoes", new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["id"] = SaedFactory.AvaliacaoId.ToString(),
                ["__RequestVerificationToken"] = SaedClient.GetAntiforgeryToken(pagina),
            }));
        }
    }
}
