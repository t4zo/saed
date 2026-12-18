using Npgsql;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Xunit;

namespace SAED.IntegrationTests
{
    // Listagem de alunos paginada no servidor (50 por página), com busca por nome ou CPF.
    // Dados: o "Aluno de Teste" do seed e 120 alunos "Paginado NNN" na turma 1.
    public class PaginacaoAlunosTests : IClassFixture<SaedFactory>
    {
        private readonly SaedFactory _factory;

        public PaginacaoAlunosTests(SaedFactory factory)
        {
            _factory = factory;
        }

        [Fact]
        public async Task Primeira_pagina_traz_so_50_alunos()
        {
            var html = await ListarAsync("");

            Assert.Equal(50, Linhas(html));
            Assert.Contains("1 a 50 de 121 alunos", html);
            Assert.Contains(@"aria-current=""page"">1<", html);
            Assert.Contains(@"href=""/administrador/alunos?pagina=3""", html);
            Assert.DoesNotContain(@"id=""dataTable""", html);
        }

        [Fact]
        public async Task Ultima_pagina_traz_o_resto_e_pagina_alem_do_fim_vira_a_ultima()
        {
            var terceira = await ListarAsync("?pagina=3");
            Assert.Equal(21, Linhas(terceira));
            Assert.Contains("101 a 121 de 121 alunos", terceira);

            var alemDoFim = await ListarAsync("?pagina=99");
            Assert.Contains("101 a 121 de 121 alunos", alemDoFim);

            var negativa = await ListarAsync("?pagina=-5");
            Assert.Contains("1 a 50 de 121 alunos", negativa);
        }

        [Fact]
        public async Task Busca_por_nome_ignora_maiusculas_e_mantem_os_filtros_na_paginacao()
        {
            var html = await ListarAsync("?busca=paginado%2001");

            // "Paginado 010" a "Paginado 019".
            Assert.Contains("1 a 10 de 10 alunos", html);
            Assert.DoesNotContain("Aluno de Teste", html);
            Assert.Contains(@"value=""paginado 01""", html);

            var todos = await ListarAsync("?busca=Paginado&etapaId=8");
            Assert.Contains("de 120 alunos", todos);
            Assert.Contains(@"href=""/administrador/alunos?pagina=2&amp;etapaId=8&amp;busca=Paginado""", todos);
        }

        [Fact]
        public async Task Busca_por_cpf_aceita_digitos_com_ou_sem_pontuacao()
        {
            Assert.Contains("1 a 1 de 1 aluno", await ListarAsync("?busca=52998224725"));
            Assert.Contains("1 a 1 de 1 aluno", await ListarAsync("?busca=529.982.247-25"));
            Assert.Contains("Aluno de Teste", await ListarAsync("?busca=982247"));
        }

        [Fact]
        public async Task Curingas_do_like_sao_texto_literal()
        {
            var html = await ListarAsync("?busca=%25");

            Assert.Contains("Nenhum aluno encontrado.", html);
            Assert.Equal(0, Linhas(html));
        }

        private async Task<string> ListarAsync(string consulta)
        {
            await PrepararAsync();
            var admin = await _factory.CreateSaedClient().LoggedInAsync(SaedFactory.AdminEmail, SaedFactory.Senha);
            return await admin.Http.GetStringAsync("/administrador/alunos" + consulta);
        }

        private static int Linhas(string html) => Regex.Matches(html, @"title=""Editar""").Count;

        private async Task PrepararAsync()
        {
            _factory.CreateSaedClient();
            await using var conexao = new NpgsqlConnection(_factory.ConnectionString);
            await conexao.OpenAsync();
            await using var comando = new NpgsqlCommand(@"
                INSERT INTO ""Alunos"" (""Id"",""TurmaId"",""Nome"",""Nascimento"",""CreatedDate"",""UpdatedDate"")
                    SELECT 1000 + n, 1, 'Paginado ' || lpad(n::text, 3, '0'), DATE '2014-01-01', now(), now()
                    FROM generate_series(1, 120) AS n
                    ON CONFLICT DO NOTHING;", conexao);
            await comando.ExecuteNonQueryAsync();
        }
    }
}
