using ClosedXML.Excel;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using MigraDoc.Rendering;
using SAED.Core.Constants;
using System;
using System.Buffers;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace SAED.Web.Services.Exportacao
{
    public enum FormatoExportacao
    {
        Csv,
        Xlsx,
        Pdf,
    }

    public record ArquivoExportado(byte[] Conteudo, string ContentType, string NomeArquivo);

    // Gera CSV, XLSX e PDF a partir de uma TabelaExportavel.
    public static class ExportadorRelatorios
    {
        private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

        public static bool TentarLerFormato(string valor, out FormatoExportacao formato) =>
            Enum.TryParse(valor, true, out formato) && Enum.IsDefined(formato);

        public static ArquivoExportado Exportar(TabelaExportavel tabela, FormatoExportacao formato) => formato switch
        {
            FormatoExportacao.Csv => new(Csv(tabela), "text/csv; charset=utf-8", $"{tabela.NomeArquivo}.csv"),
            FormatoExportacao.Xlsx => new(Xlsx(tabela), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"{tabela.NomeArquivo}.xlsx"),
            FormatoExportacao.Pdf => new(Pdf(tabela), "application/pdf", $"{tabela.NomeArquivo}.pdf"),
            _ => throw new ArgumentOutOfRangeException(nameof(formato)),
        };

        // CSV no padrão do Excel em português: separador ";", vírgula decimal e BOM UTF-8.
        // Relatórios com várias tabelas ganham a coluna "Seção" à frente.
        public static byte[] Csv(TabelaExportavel tabela)
        {
            var comSecao = tabela.Secoes.Any(x => x.Titulo is not null);
            var texto = new StringBuilder();

            var cabecalho = tabela.Colunas.AsEnumerable();
            if (comSecao)
            {
                cabecalho = cabecalho.Prepend("Seção");
            }
            texto.AppendLine(string.Join(';', cabecalho.Select(Campo)));

            foreach (var secao in tabela.Secoes)
            {
                foreach (var linha in secao.Linhas)
                {
                    var campos = linha.Select(x => x switch
                    {
                        double taxa => taxa.ToString("0.0", PtBr),
                        Pontos pontos => pontos.Valor.ToString("0.0", PtBr),
                        _ => Campo(x as string),
                    });
                    if (comSecao)
                    {
                        campos = campos.Prepend(Campo(secao.Titulo));
                    }
                    texto.AppendLine(string.Join(';', campos));
                }
            }

            return Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(texto.ToString())).ToArray();
        }

        // Aspas quando preciso e um apóstrofo antes de texto que o Excel leria como fórmula.
        private static readonly SearchValues<char> PedemAspas = SearchValues.Create(";\"\n\r");

        private static string Campo(string? valor)
        {
            valor ??= "";
            if (valor.Length > 0 && "=+-@\t\r".Contains(valor[0]))
            {
                valor = "'" + valor;
            }
            return valor.AsSpan().IndexOfAny(PedemAspas) >= 0
                ? $"\"{valor.Replace("\"", "\"\"")}\""
                : valor;
        }

        public static byte[] Xlsx(TabelaExportavel tabela)
        {
            using var pasta = new XLWorkbook();
            var planilha = pasta.Worksheets.Add("Relatório");
            var linha = 1;

            planilha.Cell(linha, 1).Value = tabela.Titulo;
            planilha.Cell(linha, 1).Style.Font.Bold = true;
            planilha.Cell(linha, 1).Style.Font.FontSize = 14;
            linha++;

            foreach (var informacao in tabela.Informacoes)
            {
                planilha.Cell(linha++, 1).Value = informacao;
            }

            foreach (var secao in tabela.Secoes)
            {
                linha++;
                if (secao.Titulo is not null)
                {
                    planilha.Cell(linha, 1).Value = secao.Titulo;
                    planilha.Cell(linha, 1).Style.Font.Bold = true;
                    linha++;
                }

                for (var coluna = 0; coluna < tabela.Colunas.Count; coluna++)
                {
                    var celula = planilha.Cell(linha, coluna + 1);
                    celula.Value = tabela.Colunas[coluna];
                    celula.Style.Font.Bold = true;
                    celula.Style.Fill.BackgroundColor = XLColor.FromHtml("#E5E5E5");
                }
                linha++;

                foreach (var valores in secao.Linhas)
                {
                    for (var coluna = 0; coluna < valores.Count; coluna++)
                    {
                        var celula = planilha.Cell(linha, coluna + 1);
                        if (valores[coluna] is double taxa)
                        {
                            celula.Value = Math.Round(taxa, 1);
                            celula.Style.NumberFormat.Format = "0.0";
                        }
                        else if (valores[coluna] is Pontos pontos)
                        {
                            celula.Value = Math.Round(pontos.Valor, 1);
                            celula.Style.NumberFormat.Format = "+0.0;-0.0;0.0";
                        }
                        else if (coluna < tabela.ColunasDeTexto)
                        {
                            // Valor de texto: nunca vira fórmula.
                            celula.Value = valores[coluna] as string ?? "";
                        }
                    }
                    linha++;
                }
            }

            planilha.Columns(1, Math.Max(tabela.Colunas.Count, 1)).AdjustToContents(1, linha, 8, 60);

            using var memoria = new MemoryStream();
            pasta.SaveAs(memoria);
            return memoria.ToArray();
        }

        public static byte[] Pdf(TabelaExportavel tabela)
        {
            FonteEmbutida.Registrar();

            var documento = new Document();
            documento.Info.Title = tabela.Titulo;
            documento.Styles[StyleNames.Normal]!.Font.Name = FonteEmbutida.Familia;

            var secaoPdf = documento.AddSection();
            secaoPdf.PageSetup = documento.DefaultPageSetup.Clone();
            // A4 deitado com as medidas explícitas: só a orientação não basta no MigraDoc.
            secaoPdf.PageSetup.PageWidth = Unit.FromCentimeter(29.7);
            secaoPdf.PageSetup.PageHeight = Unit.FromCentimeter(21);
            secaoPdf.PageSetup.LeftMargin = secaoPdf.PageSetup.RightMargin = Unit.FromCentimeter(1.5);
            secaoPdf.PageSetup.TopMargin = secaoPdf.PageSetup.BottomMargin = Unit.FromCentimeter(1.5);

            var rodape = secaoPdf.Footers.Primary.AddParagraph();
            rodape.Format.Alignment = ParagraphAlignment.Right;
            rodape.Format.Font.Size = 8;
            rodape.AddText("Página ");
            rodape.AddPageField();
            rodape.AddText(" de ");
            rodape.AddNumPagesField();

            var titulo = secaoPdf.AddParagraph(tabela.Titulo);
            titulo.Format.Font.Size = 14;
            titulo.Format.Font.Bold = true;
            titulo.Format.SpaceAfter = Unit.FromPoint(6);

            foreach (var informacao in tabela.Informacoes)
            {
                secaoPdf.AddParagraph(informacao).Format.Font.Size = 9;
            }

            // Largura útil de A4 deitado (29,7 cm menos as margens), com as colunas de texto
            // valendo o dobro das de taxa; a fonte diminui quando há muitas colunas.
            var larguraUtil = 29.7 - 3;
            var pesos = tabela.Colunas.Select((_, i) => i < tabela.ColunasDeTexto ? 2.0 : 1.0).ToList();
            var tamanhoFonte = tabela.Colunas.Count switch { > 16 => 6, > 10 => 7, _ => 9 };

            if (tabela.Secoes.Count == 0)
            {
                secaoPdf.AddParagraph("Nenhuma resposta registrada.").Format.SpaceBefore = Unit.FromPoint(12);
            }

            foreach (var secao in tabela.Secoes)
            {
                if (secao.Titulo is not null)
                {
                    var tituloSecao = secaoPdf.AddParagraph(secao.Titulo);
                    tituloSecao.Format.Font.Bold = true;
                    tituloSecao.Format.SpaceBefore = Unit.FromPoint(12);
                    tituloSecao.Format.KeepWithNext = true;
                }
                else
                {
                    secaoPdf.AddParagraph().Format.SpaceBefore = Unit.FromPoint(6);
                }

                var tabelaPdf = secaoPdf.AddTable();
                tabelaPdf.Borders.Width = 0.5;
                tabelaPdf.Borders.Color = Colors.Gray;
                tabelaPdf.Format.Font.Size = tamanhoFonte;
                tabelaPdf.TopPadding = tabelaPdf.BottomPadding = Unit.FromPoint(2);

                foreach (var peso in pesos)
                {
                    var coluna = tabelaPdf.AddColumn(Unit.FromCentimeter(larguraUtil * peso / pesos.Sum()));
                    coluna.Format.Alignment = ParagraphAlignment.Center;
                }

                var cabecalho = tabelaPdf.AddRow();
                cabecalho.HeadingFormat = true;
                cabecalho.Format.Font.Bold = true;
                cabecalho.Shading.Color = Colors.LightGray;
                for (var i = 0; i < tabela.Colunas.Count; i++)
                {
                    cabecalho.Cells[i].AddParagraph(tabela.Colunas[i]);
                }

                foreach (var valores in secao.Linhas)
                {
                    var linha = tabelaPdf.AddRow();
                    for (var i = 0; i < valores.Count; i++)
                    {
                        if (valores[i] is double taxa)
                        {
                            var paragrafo = linha.Cells[i].AddParagraph(taxa.ToString("0.#", PtBr) + "%");
                            paragrafo.Format.Font.Color = taxa >= ApplicationConstants.TaxaCorte ? Colors.DarkGreen : Colors.DarkRed;
                        }
                        else if (valores[i] is Pontos pontos)
                        {
                            var sinal = pontos.Valor > 0 ? "+" : "";
                            linha.Cells[i].AddParagraph($"{sinal}{pontos.Valor.ToString("0.#", PtBr)} p.p.");
                        }
                        else if (i >= tabela.ColunasDeTexto && valores[i] is null)
                        {
                            linha.Cells[i].AddParagraph("-");
                        }
                        else
                        {
                            linha.Cells[i].AddParagraph(valores[i] as string ?? "");
                        }
                    }
                }
            }

            var renderizador = new PdfDocumentRenderer { Document = documento };
            renderizador.RenderDocument();
            using var memoria = new MemoryStream();
            renderizador.PdfDocument.Save(memoria, false);
            return memoria.ToArray();
        }
    }
}
