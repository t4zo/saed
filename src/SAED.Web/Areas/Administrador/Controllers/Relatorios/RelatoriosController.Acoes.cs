using Microsoft.AspNetCore.Mvc;
using SAED.Core.Constants;
using SAED.Core.Entities;
using SAED.Web.Areas.Administrador.ViewModels.Relatorios;
using SAED.Web.Extensions;
using SAED.Web.Services;
using SAED.Web.Filters;
using SAED.Web.Services.Exportacao;
using System.Threading.Tasks;

namespace SAED.Web.Areas.Administrador.Controllers
{
    // Os relatórios R100 a R305: cada um é só uma combinação de medida e agrupamento.
    public partial class RelatoriosController
    {
        private const string Municipio = "Consolidado do Município";
        private const string PorEtapa = "Consolidado por Etapa";
        private const string PorDistrito = "Consolidado por Distrito";
        private const string PorDistritoEtapa = "Consolidado por Distrito > Etapa";
        private const string PorEscola = "Consolidado por Escola";
        private const string PorEscolaEtapa = "Consolidado por Escola > Etapa";
        private const string PorAluno = "Consolidado por Aluno";

        [RequerSelecao] public Task<IActionResult> R100() => Relatorio("100", Municipio, MedidaRelatorio.Disciplina, AgrupamentoRelatorio.Municipio);
        [RequerSelecao] public Task<IActionResult> R101() => Relatorio("101", PorEtapa, MedidaRelatorio.Disciplina, AgrupamentoRelatorio.Etapa);
        [RequerSelecao] public Task<IActionResult> R102() => Relatorio("102", PorDistrito, MedidaRelatorio.Disciplina, AgrupamentoRelatorio.Distrito);
        [RequerSelecao] public Task<IActionResult> R103() => Relatorio("103", PorDistritoEtapa, MedidaRelatorio.Disciplina, AgrupamentoRelatorio.DistritoEtapa);
        [RequerSelecao] public Task<IActionResult> R104() => Relatorio("104", PorEscola, MedidaRelatorio.Disciplina, AgrupamentoRelatorio.Escola);
        [RequerSelecao] public Task<IActionResult> R105() => Relatorio("105", PorEscolaEtapa, MedidaRelatorio.Disciplina, AgrupamentoRelatorio.EscolaEtapa);
        [RequerSelecao] public Task<IActionResult> R106() => Relatorio("106", PorAluno, MedidaRelatorio.Disciplina, AgrupamentoRelatorio.EscolaAluno);

        [RequerSelecao] public Task<IActionResult> R200() => Relatorio("200", Municipio, MedidaRelatorio.Tema, AgrupamentoRelatorio.Municipio);
        [RequerSelecao] public Task<IActionResult> R201() => Relatorio("201", PorEtapa, MedidaRelatorio.Tema, AgrupamentoRelatorio.Etapa);
        [RequerSelecao] public Task<IActionResult> R202() => Relatorio("202", PorDistrito, MedidaRelatorio.Tema, AgrupamentoRelatorio.Distrito);
        [RequerSelecao] public Task<IActionResult> R203() => Relatorio("203", PorDistritoEtapa, MedidaRelatorio.Tema, AgrupamentoRelatorio.DistritoEtapa);
        [RequerSelecao] public Task<IActionResult> R204() => Relatorio("204", PorEscola, MedidaRelatorio.Tema, AgrupamentoRelatorio.Escola);
        [RequerSelecao] public Task<IActionResult> R205() => Relatorio("205", PorEscolaEtapa, MedidaRelatorio.Tema, AgrupamentoRelatorio.EscolaEtapa);

        [RequerSelecao] public Task<IActionResult> R300() => Relatorio("300", Municipio, MedidaRelatorio.Descritor, AgrupamentoRelatorio.Municipio);
        [RequerSelecao] public Task<IActionResult> R301() => Relatorio("301", PorEtapa, MedidaRelatorio.Descritor, AgrupamentoRelatorio.Etapa);
        [RequerSelecao] public Task<IActionResult> R302() => Relatorio("302", PorDistrito, MedidaRelatorio.Descritor, AgrupamentoRelatorio.Distrito);
        [RequerSelecao] public Task<IActionResult> R303() => Relatorio("303", PorDistritoEtapa, MedidaRelatorio.Descritor, AgrupamentoRelatorio.DistritoEtapa);
        [RequerSelecao] public Task<IActionResult> R304() => Relatorio("304", PorEscola, MedidaRelatorio.Descritor, AgrupamentoRelatorio.Escola);
        [RequerSelecao] public Task<IActionResult> R305() => Relatorio("305", PorEscolaEtapa, MedidaRelatorio.Descritor, AgrupamentoRelatorio.EscolaEtapa);

        private async Task<IActionResult> Relatorio(string codigo, string titulo, MedidaRelatorio medida, AgrupamentoRelatorio agrupamento)
        {
            var avaliacao = await HttpContext.AvaliacaoSelecionadaAsync();
            var respostas = await CarregarRespostasAsync(avaliacao.Id);
            var relatorio = MontadorRelatorio.Montar(codigo, titulo, medida, agrupamento, respostas);
            relatorio.EscopoRestrito = await _escopo.EscolasAsync() is not null;

            // ?formato=csv|xlsx|pdf baixa o mesmo relatório como arquivo.
            string? formato = Request.Query["formato"];
            if (!string.IsNullOrEmpty(formato))
            {
                return Exportar(relatorio.ParaExportacao(avaliacao.Codigo), formato);
            }

            return View("Relatorio", relatorio);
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
