using SAED.Web.Services.Relatorios;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using Xunit;

namespace SAED.IntegrationTests
{
    public class CatalogoRelatoriosTests : IClassFixture<SaedFactory>
    {
        private readonly SaedFactory _factory;

        public CatalogoRelatoriosTests(SaedFactory factory)
        {
            _factory = factory;
        }

        [Theory]
        [InlineData(0, 0, null)]
        [InlineData(1, 3, 33.3)]
        [InlineData(2, 3, 66.7)]
        [InlineData(3, 3, 100.0)]
        [InlineData(0, 5, 0.0)]
        public void Taxa_de_acerto_e_corretas_sobre_respostas_com_uma_casa(int corretas, int respostas, double? esperada)
        {
            Assert.Equal(esperada, TaxaDeAcerto.Calcular(corretas, respostas));
        }

        [Fact]
        public void Catalogo_tem_os_19_relatorios_sem_repetir_codigo()
        {
            var codigos = CatalogoRelatorios.Todos.Select(x => x.Codigo).ToList();
            Assert.Equal(19, codigos.Count);
            Assert.Equal(codigos.Count, codigos.Distinct().Count());
            Assert.Null(CatalogoRelatorios.Buscar("999"));
        }

        // A lista de relatórios é gerada do catálogo, e cada link abre o relatório.
        [Fact]
        public async Task Lista_de_relatorios_leva_a_todos_os_do_catalogo()
        {
            var admin = await _factory.CreateSaedClient().LoggedInAsync(SaedFactory.AdminEmail, SaedFactory.Senha);
            var html = await admin.Http.GetStringAsync($"/administrador/avaliacao/{SaedFactory.AvaliacaoId}/relatorios");

            foreach (var relatorio in CatalogoRelatorios.Todos)
            {
                var url = $"/administrador/avaliacao/{SaedFactory.AvaliacaoId}/relatorios/r{relatorio.Codigo}";
                Assert.Contains($"href=\"{url}\"", html);
                var pagina = WebUtility.HtmlDecode(await admin.Http.GetStringAsync(url));
                Assert.Contains(relatorio.Titulo, pagina);
            }
        }
    }
}
