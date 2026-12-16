using ClosedXML.Excel;
using SAED.Web.Services.Exportacao;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using Xunit;

namespace SAED.IntegrationTests
{
    // Download dos relatórios em CSV, XLSX e PDF (?formato=...). Na avaliação 2 o "Aluno de
    // Teste" acertou a única questão que respondeu.
    public class ExportacaoTests : IClassFixture<SaedFactory>
    {
        private readonly SaedFactory _factory;

        public ExportacaoTests(SaedFactory factory)
        {
            _factory = factory;
        }

        public static IEnumerable<object[]> RelatoriosEFormatos() =>
            from relatorio in new[]
            {
                "r100", "r101", "r102", "r103", "r104", "r105", "r106",
                "r200", "r201", "r202", "r203", "r204", "r205",
                "r300", "r301", "r302", "r303", "r304", "r305",
            }
            from formato in new[] { "csv", "xlsx", "pdf" }
            select new object[] { relatorio, formato };

        [Theory]
        [MemberData(nameof(RelatoriosEFormatos))]
        public async Task Todos_os_relatorios_exportam_nos_tres_formatos(string relatorio, string formato)
        {
            var client = await AdminComAvaliacaoAsync(SaedFactory.AvaliacaoRespondidaId);

            var response = await client.Http.GetAsync($"/administrador/relatorios/{relatorio}?formato={formato}");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal($"{relatorio.ToUpperInvariant()}-TESTE.2.{formato}", response.Content.Headers.ContentDisposition?.FileNameStar);
            Assert.NotEmpty(await response.Content.ReadAsByteArrayAsync());
        }

        [Fact]
        public async Task Csv_tem_bom_separador_e_virgula_decimal()
        {
            var client = await AdminComAvaliacaoAsync(SaedFactory.AvaliacaoRespondidaId);

            var response = await client.Http.GetAsync("/administrador/relatorios/r106?formato=csv");
            var bytes = await response.Content.ReadAsByteArrayAsync();

            Assert.Equal("text/csv", response.Content.Headers.ContentType?.MediaType);
            Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, bytes.Take(3));
            var texto = Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
            var linhas = texto.Split(new[] { "\r\n", "\n" }, System.StringSplitOptions.RemoveEmptyEntries);
            // R106 tem uma seção por escola: a primeira coluna é a seção.
            Assert.StartsWith("Seção;", linhas[0]);
            Assert.Contains(linhas, x => x.Contains(";Aluno de Teste;") && x.Contains(";100,0"));
        }

        [Fact]
        public async Task Xlsx_tem_texto_e_taxas_numericas()
        {
            var client = await AdminComAvaliacaoAsync(SaedFactory.AvaliacaoRespondidaId);

            var bytes = await client.Http.GetByteArrayAsync("/administrador/relatorios/r106?formato=xlsx");

            using var pasta = new XLWorkbook(new MemoryStream(bytes));
            var planilha = pasta.Worksheet(1);
            Assert.StartsWith("106 - ", planilha.Cell(1, 1).GetString());
            var aluno = planilha.CellsUsed().Single(x => x.GetString() == "Aluno de Teste");
            var taxa = aluno.WorksheetRow().CellsUsed().Last();
            Assert.Equal(XLDataType.Number, taxa.DataType);
            Assert.Equal(100.0, taxa.GetDouble());
        }

        [Fact]
        public async Task Pdf_e_um_pdf()
        {
            var client = await AdminComAvaliacaoAsync(SaedFactory.AvaliacaoRespondidaId);

            var response = await client.Http.GetAsync("/administrador/relatorios/r100?formato=pdf");
            var bytes = await response.Content.ReadAsByteArrayAsync();

            Assert.Equal("application/pdf", response.Content.Headers.ContentType?.MediaType);
            Assert.Equal("%PDF-", Encoding.ASCII.GetString(bytes, 0, 5));
            // A4 deitado (842 x 595 pontos): retrato cortava as tabelas largas.
            Assert.Matches(@"/MediaBox\s*\[\s*0 0 841\.89 595\.27", Encoding.ASCII.GetString(bytes));
        }

        [Fact]
        public async Task Relatorio_sem_respostas_tambem_exporta()
        {
            var client = await AdminComAvaliacaoAsync(SaedFactory.AvaliacaoId);

            var response = await client.Http.GetAsync("/administrador/relatorios/r104?formato=pdf");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        [Fact]
        public async Task Formato_desconhecido_responde_400()
        {
            var client = await AdminComAvaliacaoAsync(SaedFactory.AvaliacaoRespondidaId);

            var response = await client.Http.GetAsync("/administrador/relatorios/r100?formato=docx");

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        [Fact]
        public async Task Tela_do_relatorio_tem_os_links_de_download()
        {
            var client = await AdminComAvaliacaoAsync(SaedFactory.AvaliacaoRespondidaId);

            var html = await client.Http.GetStringAsync("/administrador/relatorios/r100");

            Assert.Contains(@"href=""/administrador/relatorios/r100?formato=csv""", html);
            Assert.Contains(@"href=""/administrador/relatorios/r100?formato=xlsx""", html);
            Assert.Contains(@"href=""/administrador/relatorios/r100?formato=pdf""", html);
        }

        [Theory]
        [InlineData("csv")]
        [InlineData("xlsx")]
        [InlineData("pdf")]
        public async Task Evolucao_exporta_com_os_filtros_da_tela(string formato)
        {
            var client = await _factory.CreateSaedClient().LoggedInAsync(SaedFactory.AdminEmail, SaedFactory.Senha);

            var response = await client.Http.GetAsync($"/administrador/relatorios/evolucao?Medida=Tema&formato={formato}");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal($"Evolucao-Tema.{formato}", response.Content.Headers.ContentDisposition?.FileNameStar);
            if (formato == "csv")
            {
                var texto = Encoding.UTF8.GetString(await response.Content.ReadAsByteArrayAsync());
                Assert.Contains("Disciplina;Tema;TESTE.2 (1 aluno)", texto);
            }
        }

        [Fact]
        public async Task Tela_de_evolucao_mantem_os_filtros_nos_links()
        {
            var client = await _factory.CreateSaedClient().LoggedInAsync(SaedFactory.AdminEmail, SaedFactory.Senha);

            var html = await client.Http.GetStringAsync("/administrador/relatorios/evolucao?Medida=Tema");

            Assert.Contains(@"href=""/administrador/relatorios/evolucao?Medida=Tema&amp;formato=pdf""", html);
        }

        [Fact]
        public async Task Relatorios_exigem_permissao_tambem_para_exportar()
        {
            var aluno = await _factory.CreateAlunoClientAsync();

            var response = await aluno.Http.GetAsync("/administrador/relatorios/r100?formato=csv");

            Assert.NotEqual(HttpStatusCode.OK, response.StatusCode);
            Assert.NotEqual("text/csv", response.Content.Headers.ContentType?.MediaType);
        }

        // O CSV não pode virar fórmula no Excel e precisa de aspas em ";" e aspas.
        [Fact]
        public void Csv_neutraliza_formulas_e_escapa_separadores()
        {
            var tabela = new TabelaExportavel
            {
                Colunas = new() { "Nome", "Taxa" },
                ColunasDeTexto = 1,
                Secoes = new()
                {
                    new SecaoExportavel
                    {
                        Linhas = new()
                        {
                            new List<object?> { "=HYPERLINK(\"x\")", 50.0 },
                            new List<object?> { "Silva; Souza", null },
                            new List<object?> { "-1", 72.26 },
                        },
                    },
                },
            };

            var texto = Encoding.UTF8.GetString(ExportadorRelatorios.Csv(tabela)).TrimStart('﻿');
            var linhas = texto.Split(new[] { "\r\n", "\n" }, System.StringSplitOptions.RemoveEmptyEntries);

            Assert.Equal("Nome;Taxa", linhas[0]);
            Assert.Equal("\"'=HYPERLINK(\"\"x\"\")\";50,0", linhas[1]);
            Assert.Equal("\"Silva; Souza\";", linhas[2]);
            Assert.Equal("'-1;72,3", linhas[3]);
        }

        private async Task<SaedClient> AdminComAvaliacaoAsync(int avaliacaoId)
        {
            var client = await _factory.CreateSaedClient().LoggedInAsync(SaedFactory.AdminEmail, SaedFactory.Senha);
            var page = await client.Http.GetStringAsync("/avaliacoes");
            var response = await client.Http.PostAsync("/avaliacoes", new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["id"] = avaliacaoId.ToString(),
                ["__RequestVerificationToken"] = SaedClient.GetAntiforgeryToken(page),
            }));
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            return client;
        }
    }
}
