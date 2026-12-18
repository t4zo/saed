using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SAED.Core.Constants;
using SAED.Web.Areas.Administrador.ViewModels.Relatorios;
using SAED.Web.Filters;
using SAED.Web.Services;
using SAED.Web.Services.Exportacao;
using SAED.Web.Services.Relatorios;
using System.Threading.Tasks;

namespace SAED.Web.Areas.Administrador.Controllers
{
    // Só a parte HTTP: as contas ficam no ServicoDeRelatorios e a lista de relatórios no
    // CatalogoRelatorios. ?formato=csv|xlsx|pdf baixa a mesma tabela como arquivo.
    [Area(AuthorizationConstants.Areas.Administrador)]
    [Authorize(AuthorizationConstants.Permissions.Relatorios.View)]
    public class RelatoriosController : Controller
    {
        private readonly ServicoDeRelatorios _relatorios;

        public RelatoriosController(ServicoDeRelatorios relatorios)
        {
            _relatorios = relatorios;
        }

        public IActionResult Index()
        {
            return View();
        }

        // Um endereço por relatório (/relatorios/r106...), como sempre foi.
        [RequerSelecao] public Task<IActionResult> R100(string? formato = null) => Relatorio("100", formato);
        [RequerSelecao] public Task<IActionResult> R101(string? formato = null) => Relatorio("101", formato);
        [RequerSelecao] public Task<IActionResult> R102(string? formato = null) => Relatorio("102", formato);
        [RequerSelecao] public Task<IActionResult> R103(string? formato = null) => Relatorio("103", formato);
        [RequerSelecao] public Task<IActionResult> R104(string? formato = null) => Relatorio("104", formato);
        [RequerSelecao] public Task<IActionResult> R105(string? formato = null) => Relatorio("105", formato);
        [RequerSelecao] public Task<IActionResult> R106(string? formato = null) => Relatorio("106", formato);

        [RequerSelecao] public Task<IActionResult> R200(string? formato = null) => Relatorio("200", formato);
        [RequerSelecao] public Task<IActionResult> R201(string? formato = null) => Relatorio("201", formato);
        [RequerSelecao] public Task<IActionResult> R202(string? formato = null) => Relatorio("202", formato);
        [RequerSelecao] public Task<IActionResult> R203(string? formato = null) => Relatorio("203", formato);
        [RequerSelecao] public Task<IActionResult> R204(string? formato = null) => Relatorio("204", formato);
        [RequerSelecao] public Task<IActionResult> R205(string? formato = null) => Relatorio("205", formato);

        [RequerSelecao] public Task<IActionResult> R300(string? formato = null) => Relatorio("300", formato);
        [RequerSelecao] public Task<IActionResult> R301(string? formato = null) => Relatorio("301", formato);
        [RequerSelecao] public Task<IActionResult> R302(string? formato = null) => Relatorio("302", formato);
        [RequerSelecao] public Task<IActionResult> R303(string? formato = null) => Relatorio("303", formato);
        [RequerSelecao] public Task<IActionResult> R304(string? formato = null) => Relatorio("304", formato);
        [RequerSelecao] public Task<IActionResult> R305(string? formato = null) => Relatorio("305", formato);

        // Evolução entre avaliações: não depende da avaliação escolhida.
        public async Task<IActionResult> Evolucao(EvolucaoViewModel filtros, string? formato = null)
        {
            var modelo = await _relatorios.EvolucaoAsync(filtros);
            return string.IsNullOrEmpty(formato) ? View(modelo) : Exportar(modelo.ParaExportacao(), formato);
        }

        private async Task<IActionResult> Relatorio(string codigo, string? formato)
        {
            var definicao = CatalogoRelatorios.Buscar(codigo);
            if (definicao is null)
            {
                return NotFound();
            }

            var avaliacao = await HttpContext.AvaliacaoSelecionadaAsync();
            var relatorio = await _relatorios.MontarAsync(definicao, avaliacao.Id);
            return string.IsNullOrEmpty(formato)
                ? View("Relatorio", relatorio)
                : Exportar(relatorio.ParaExportacao(avaliacao.Codigo), formato);
        }

        private IActionResult Exportar(TabelaExportavel tabela, string formato)
        {
            if (!ExportadorRelatorios.TentarLerFormato(formato, out var lido))
            {
                return BadRequest();
            }

            var arquivo = ExportadorRelatorios.Exportar(tabela, lido);
            return File(arquivo.Conteudo, arquivo.ContentType, arquivo.NomeArquivo);
        }
    }
}
