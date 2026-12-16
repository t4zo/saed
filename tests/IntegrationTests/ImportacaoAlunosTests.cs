using Npgsql;
using SAED.Web.Services;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Xunit;

namespace SAED.IntegrationTests
{
    // Banco próprio: os alunos importados aqui não afetam as outras classes de teste.
    public class ImportacaoAlunosTests : IClassFixture<SaedFactory>
    {
        private readonly SaedFactory _factory;

        public ImportacaoAlunosTests(SaedFactory factory)
        {
            _factory = factory;
        }

        [Fact]
        public void Leitor_de_csv_entende_aspas_virgula_e_quebra_de_linha()
        {
            var linhas = ImportadorAlunos.Csv.Ler("nome,cpf\r\n\"Silva, Ana\",1\n\"Diz \"\"oi\"\"\nduas linhas\",2").ToList();

            Assert.Equal(3, linhas.Count);
            Assert.Equal(new[] { "Silva, Ana", "1" }, linhas[1]);
            Assert.Equal(new[] { "Diz \"oi\"\nduas linhas", "2" }, linhas[2]);
        }

        [Fact]
        public async Task Previa_aponta_o_erro_de_cada_linha_e_confirmacao_grava_so_as_validas()
        {
            var client = await _factory.CreateSaedClient().LoggedInAsync(SaedFactory.AdminEmail, SaedFactory.Senha);
            var (escola, etapa) = await TurmaDeTesteAsync();

            var csv = $"escola;etapa;turma;sala;nome;nascimento;cpf\r\n" +
                      $"{escola.ToUpperInvariant()};{etapa};turma de teste;;Ana Importada;15/03/2015;123.456.789-09\r\n" +
                      $"{escola};{etapa};Turma de teste;;CPF Errado;15/03/2015;123.456.789-00\r\n" +
                      $"{escola};{etapa};Turma de teste;;Já Existe;15/03/2015;529.982.247-25\r\n" +
                      $"{escola};{etapa};Turma Inexistente;;Sem Turma;15/03/2015;987.654.321-00\r\n" +
                      $"{escola};{etapa};Turma de teste;;Data Ruim;31/02/2015;111.444.777-35\r\n";

            var previa = await EnviarAsync(client, Encoding.UTF8.GetBytes(csv));

            Assert.Contains("1 prontas para importar", WebUtility.HtmlDecode(previa));
            Assert.Contains("CPF inválido.", WebUtility.HtmlDecode(previa));
            Assert.Contains("CPF já cadastrado.", WebUtility.HtmlDecode(previa));
            Assert.Contains("Turma não encontrada", WebUtility.HtmlDecode(previa));
            Assert.Contains("Nascimento inválido", WebUtility.HtmlDecode(previa));
            Assert.Equal(0L, await LerAsync<long>(@"SELECT count(*) FROM ""Alunos"" WHERE ""Nome"" = 'Ana Importada'"));

            var resposta = await ConfirmarAsync(client, previa);

            Assert.Equal(HttpStatusCode.Redirect, resposta.StatusCode);
            Assert.Equal(1L, await LerAsync<long>(@"SELECT count(*) FROM ""Alunos"" WHERE ""Nome"" = 'Ana Importada' AND ""Cpf_Codigo"" = '123.456.789-09'"));
            Assert.Equal(1L, await LerAsync<long>(@"SELECT count(*) FROM ""AspNetUsers"" WHERE ""UserName"" = '12345678909'"));
            Assert.Equal(1L, await LerAsync<long>(@"SELECT count(*) FROM ""AspNetUserRoles"" ur
                JOIN ""AspNetUsers"" u ON u.""Id"" = ur.""UserId"" JOIN ""AspNetRoles"" r ON r.""Id"" = ur.""RoleId""
                WHERE u.""UserName"" = '12345678909' AND r.""Name"" = 'Aluno'"));

            // A conta gravada em lote não tem senha: o aluno entra com o código de acesso.
            Assert.Equal(1L, await LerAsync<long>(@"SELECT count(*) FROM ""AspNetUsers"" WHERE ""UserName"" = '12345678909' AND ""PasswordHash"" IS NULL"));
            var alunoId = await LerAsync<int>(@"SELECT ""Id"" FROM ""Alunos"" WHERE ""Nome"" = 'Ana Importada'");
            var codigo = await _factory.GerarCodigoAsync(alunoId: alunoId);
            var login = await _factory.CreateSaedClient().LoginDoAlunoAsync("12345678909", codigo);
            Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);
            Assert.Equal($"/aplicador/selecao/{alunoId}", login.Headers.Location?.OriginalString);

            // Confirmar a mesma prévia de novo não duplica: o CPF agora já está cadastrado.
            var repetida = await ConfirmarAsync(client, previa);
            Assert.Equal(HttpStatusCode.OK, repetida.StatusCode);
            Assert.Contains("Os dados mudaram desde a prévia", WebUtility.HtmlDecode(await repetida.Content.ReadAsStringAsync()));
            Assert.Equal(1L, await LerAsync<long>(@"SELECT count(*) FROM ""Alunos"" WHERE ""Nome"" = 'Ana Importada'"));
        }

        // Conta de acesso que sobrou (aluno removido à mão, por exemplo): o CPF não vira usuário de novo.
        [Fact]
        public async Task Cpf_que_ja_tem_usuario_nao_e_importado()
        {
            var client = await _factory.CreateSaedClient().LoggedInAsync(SaedFactory.AdminEmail, SaedFactory.Senha);
            var (escola, etapa) = await TurmaDeTesteAsync();
            await ExecutarAsync(@"INSERT INTO ""AspNetUsers"" (""UserName"",""NormalizedUserName"",""Email"",""NormalizedEmail"",""EmailConfirmed"",
                ""PhoneNumberConfirmed"",""TwoFactorEnabled"",""LockoutEnabled"",""AccessFailedCount"",""LastLogin"",""CreatedDate"",""UpdatedDate"")
                VALUES ('93541134780','93541134780','93541134780','93541134780',false,false,false,true,0,now(),now(),now())");

            var previa = WebUtility.HtmlDecode(await EnviarAsync(client, Encoding.UTF8.GetBytes(
                $"escola;etapa;turma;nome;nascimento;cpf\r\n{escola};{etapa};Turma de teste;Conta Antiga;15/03/2015;935.411.347-80\r\n")));

            Assert.Contains("Já existe um usuário com este CPF.", previa);
            Assert.Contains("0 prontas para importar", previa);
        }

        [Fact]
        public async Task Planilha_do_excel_em_windows_1252_mantem_os_acentos()
        {
            var client = await _factory.CreateSaedClient().LoggedInAsync(SaedFactory.AdminEmail, SaedFactory.Senha);
            var (escola, etapa) = await TurmaDeTesteAsync();
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

            var csv = $"escola;etapa;turma;sala;nome;nascimento;cpf\r\n{escola};{etapa};Turma de teste;;João Conceição;01/02/2014;222.333.666-38\r\n";
            var previa = await EnviarAsync(client, Encoding.GetEncoding(1252).GetBytes(csv));

            Assert.Contains("João Conceição", WebUtility.HtmlDecode(previa));
            Assert.Contains("1 prontas para importar", WebUtility.HtmlDecode(previa));
        }

        [Fact]
        public async Task Arquivo_sem_as_colunas_obrigatorias_e_recusado()
        {
            var client = await _factory.CreateSaedClient().LoggedInAsync(SaedFactory.AdminEmail, SaedFactory.Senha);

            var previa = await EnviarAsync(client, Encoding.UTF8.GetBytes("nome;cpf\r\nFulano;123\r\n"));

            Assert.Contains("Faltam colunas no cabeçalho: escola, etapa, turma, nascimento", WebUtility.HtmlDecode(previa));
            Assert.DoesNotContain("Importar 0", WebUtility.HtmlDecode(previa));
        }

        private static async Task<string> EnviarAsync(SaedClient client, byte[] arquivo)
        {
            var pagina = await client.Http.GetStringAsync("/administrador/importacaoalunos");
            using var form = new MultipartFormDataContent
            {
                { new StringContent(SaedClient.GetAntiforgeryToken(pagina)), "__RequestVerificationToken" },
                { new ByteArrayContent(arquivo), "arquivo", "alunos.csv" },
            };
            var resposta = await client.Http.PostAsync("/administrador/importacaoalunos", form);
            Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
            return await resposta.Content.ReadAsStringAsync();
        }

        private static Task<HttpResponseMessage> ConfirmarAsync(SaedClient client, string previa)
        {
            var dados = WebUtility.HtmlDecode(Regex.Match(previa, @"name=""dados"" value=""([^""]*)""").Groups[1].Value);
            return client.Http.PostAsync("/administrador/importacaoalunos/confirmar", new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["dados"] = dados,
                ["__RequestVerificationToken"] = SaedClient.GetAntiforgeryToken(previa),
            }));
        }

        private async Task<(string Escola, string Etapa)> TurmaDeTesteAsync()
        {
            var escola = await LerAsync<string>(@"SELECT e.""Nome"" FROM ""Salas"" s JOIN ""Escolas"" e ON e.""Id"" = s.""EscolaId"" WHERE s.""Id"" = 1");
            var etapa = await LerAsync<string>(@"SELECT ""Nome"" FROM ""Etapas"" WHERE ""Id"" = 8");
            return (escola, etapa);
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
