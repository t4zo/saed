using Npgsql;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Xunit;

namespace SAED.IntegrationTests
{
    public class AuditoriaTests : IClassFixture<SaedFactory>
    {
        private readonly SaedFactory _factory;

        public AuditoriaTests(SaedFactory factory)
        {
            _factory = factory;
        }

        [Fact]
        public async Task Alteracao_feita_na_tela_fica_registrada_com_usuario_e_valores()
        {
            var admin = await _factory.CreateSaedClient().LoggedInAsync(SaedFactory.AdminEmail, SaedFactory.Senha);
            var pagina = await admin.Http.GetStringAsync("/administrador/salas/edit/1");
            var escolaId = Regex.Match(pagina, @"<option selected=""selected"" value=""(\d+)""").Groups[1].Value;

            var response = await admin.Http.PostAsync("/administrador/salas/edit/1", new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["Id"] = "1",
                ["EscolaId"] = escolaId,
                ["Nome"] = "Sala auditada",
                ["Capacidade"] = "30",
                ["Area"] = "40",
                ["__RequestVerificationToken"] = SaedClient.GetAntiforgeryToken(pagina),
            }));
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);

            var alteracoes = await LerAsync<string>(@"SELECT ""Alteracoes""::text FROM ""Auditoria""
                WHERE ""Entidade"" = 'Sala' AND ""Chave"" = '1' AND ""Acao"" = 'Alteração' AND ""Usuario"" = 'admin.teste@saed.local'
                ORDER BY ""Id"" DESC LIMIT 1");
            Assert.True(alteracoes is not null, await LerAsync<string>(@"SELECT string_agg(""Usuario"" || '|' || ""Acao"" || '|' || ""Entidade"" || '|' || coalesce(""Chave"",'') || '|' || ""Alteracoes""::text, E'\n') FROM ""Auditoria"""));
            Assert.Contains("\"Nome\"", alteracoes);
            Assert.Contains("Sala de teste", alteracoes);
            Assert.Contains("Sala auditada", alteracoes);
            // Só o que mudou: a área continuou 40.
            Assert.DoesNotContain("\"Area\"", alteracoes);

            // A tela é do Superuser: o administrador não entra.
            var negado = await admin.Http.GetAsync("/administrador/auditoria");
            Assert.Equal(HttpStatusCode.Redirect, negado.StatusCode);
            Assert.Contains("accessdenied", negado.Headers.Location?.OriginalString.ToLowerInvariant());

            var superuser = await _factory.CreateSaedClient().LoggedInAsync(SaedFactory.SuperuserEmail, SaedFactory.Senha);
            var tela = WebUtility.HtmlDecode(await superuser.Http.GetStringAsync("/administrador/auditoria?Entidade=Sala&Chave=1"));
            Assert.Contains("admin.teste@saed.local", tela);
            Assert.Contains("Sala auditada", tela);
        }

        // Antes as telas de Grupos e Usuários gravavam o tipo "Permissions" e a autorização só lia
        // "Permission": um grupo criado pela tela não liberava nada.
        [Fact]
        public async Task Permissao_dada_pela_tela_de_grupos_libera_o_acesso_e_fica_na_auditoria()
        {
            var superuser = await _factory.CreateSaedClient().LoggedInAsync(SaedFactory.SuperuserEmail, SaedFactory.Senha);

            var criarGrupo = await superuser.Http.GetStringAsync("/administrador/grupos/create");
            var grupo = await superuser.Http.PostAsync("/administrador/grupos/create", new FormUrlEncodedContent(new[]
            {
                new KeyValuePair<string, string>("Nome", "Consulta de alunos"),
                new KeyValuePair<string, string>("PermissoesEscolhidas", "Permissions.Alunos.View"),
                new KeyValuePair<string, string>("__RequestVerificationToken", SaedClient.GetAntiforgeryToken(criarGrupo)),
            }));
            Assert.Equal(HttpStatusCode.Redirect, grupo.StatusCode);

            var criarUsuario = await superuser.Http.GetStringAsync("/administrador/usuarios/create");
            var usuario = await superuser.Http.PostAsync("/administrador/usuarios/create", new FormUrlEncodedContent(new[]
            {
                new KeyValuePair<string, string>("Usuario.UserName", "consulta.teste@saed.local"),
                new KeyValuePair<string, string>("Usuario.Email", "consulta.teste@saed.local"),
                new KeyValuePair<string, string>("Password", SaedFactory.Senha),
                new KeyValuePair<string, string>("RolesEscolhidas", "Consulta de alunos"),
                new KeyValuePair<string, string>("__RequestVerificationToken", SaedClient.GetAntiforgeryToken(criarUsuario)),
            }));
            Assert.Equal(HttpStatusCode.Redirect, usuario.StatusCode);

            Assert.Equal(0L, await LerAsync<long>(@"SELECT count(*) FROM ""AspNetRoleClaims"" WHERE ""ClaimType"" <> 'Permission'"));

            var consulta = await _factory.CreateSaedClient().LoggedInAsync("consulta.teste@saed.local", SaedFactory.Senha);
            var alunos = await consulta.Http.GetAsync("/administrador/alunos");
            Assert.Equal(HttpStatusCode.OK, alunos.StatusCode);

            // Quem deu a permissão, e a quem, aparece na auditoria.
            Assert.Equal(1L, await LerAsync<long>(@"SELECT count(*) FROM ""Auditoria""
                WHERE ""Entidade"" = 'IdentityRoleClaim' AND ""Acao"" = 'Criação' AND ""Usuario"" = 'super.teste@saed.local'
                AND ""Alteracoes""::text LIKE '%Permissions.Alunos.View%'"));
        }

        [Fact]
        public async Task Cpf_e_senha_nao_aparecem_na_auditoria()
        {
            var superuser = await _factory.CreateSaedClient().LoggedInAsync(SaedFactory.SuperuserEmail, SaedFactory.Senha);
            var criarUsuario = await superuser.Http.GetStringAsync("/administrador/usuarios/create");
            var usuario = await superuser.Http.PostAsync("/administrador/usuarios/create", new FormUrlEncodedContent(new[]
            {
                new KeyValuePair<string, string>("Usuario.UserName", "12345678909"),
                new KeyValuePair<string, string>("Usuario.Email", "cpf.teste@saed.local"),
                new KeyValuePair<string, string>("Password", SaedFactory.Senha),
                new KeyValuePair<string, string>("__RequestVerificationToken", SaedClient.GetAntiforgeryToken(criarUsuario)),
            }));
            Assert.Equal(HttpStatusCode.Redirect, usuario.StatusCode);

            var registros = await LerAsync<string>(@"SELECT string_agg(""Alteracoes""::text, ' ') FROM ""Auditoria"" WHERE ""Entidade"" = 'ApplicationUser'");
            Assert.Contains("***.456.789-**", registros);
            Assert.DoesNotContain("12345678909", registros);
            Assert.DoesNotContain("PasswordHash", registros);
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
