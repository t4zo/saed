using System;
using System.Text;
using System.Text.Json;

namespace SAED.Web.Extensions
{
    public static class TextoRicoExtensions
    {
        // Enunciados e alternativas são guardados como delta do Quill (JSON). Para listagens,
        // basta o texto: junta os trechos inseridos e corta no limite pedido.
        public static string ParaTextoSimples(this string? conteudo, int limite = 120)
        {
            if (string.IsNullOrWhiteSpace(conteudo))
            {
                return string.Empty;
            }

            var texto = new StringBuilder();
            try
            {
                using var documento = JsonDocument.Parse(conteudo);
                if (documento.RootElement.ValueKind == JsonValueKind.Object
                    && documento.RootElement.TryGetProperty("ops", out var operacoes)
                    && operacoes.ValueKind == JsonValueKind.Array)
                {
                    foreach (var operacao in operacoes.EnumerateArray())
                    {
                        if (operacao.ValueKind == JsonValueKind.Object
                            && operacao.TryGetProperty("insert", out var inserido)
                            && inserido.ValueKind == JsonValueKind.String)
                        {
                            texto.Append(inserido.GetString());
                        }
                    }
                }
                else
                {
                    texto.Append(conteudo);
                }
            }
            catch (JsonException)
            {
                texto.Append(conteudo);
            }

            var resultado = string.Join(' ', texto.ToString().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
            return resultado.Length <= limite ? resultado : resultado[..(limite - 1)].TrimEnd() + "…";
        }
    }
}
