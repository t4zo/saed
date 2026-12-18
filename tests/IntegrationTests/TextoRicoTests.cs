using SAED.Web.Extensions;
using Xunit;

namespace SAED.IntegrationTests
{
    // A listagem de questões mostra o enunciado como texto, não o JSON do editor.
    public class TextoRicoTests
    {
        [Fact]
        public void Junta_os_trechos_do_delta_do_quill()
        {
            const string delta = "{\"ops\":[{\"insert\":\"Qual é \"},{\"attributes\":{\"bold\":true},\"insert\":\"a capital\"},{\"insert\":\" da Bahia?\\n\"}]}";

            Assert.Equal("Qual é a capital da Bahia?", delta.ParaTextoSimples());
        }

        [Fact]
        public void Ignora_imagens_e_outros_embutidos()
        {
            const string delta = "{\"ops\":[{\"insert\":\"Observe:\\n\"},{\"insert\":{\"image\":\"data:image/png;base64,AAAA\"}},{\"insert\":\"\\nResponda.\\n\"}]}";

            Assert.Equal("Observe: Responda.", delta.ParaTextoSimples());
        }

        [Theory]
        [InlineData("Enunciado", "Enunciado")]
        [InlineData("", "")]
        [InlineData(null, "")]
        [InlineData("[1,2]", "[1,2]")]
        public void Texto_que_nao_e_delta_fica_como_esta(string? conteudo, string esperado)
        {
            Assert.Equal(esperado, conteudo.ParaTextoSimples());
        }

        [Fact]
        public void Corta_no_limite_com_reticencias()
        {
            var texto = new string('a', 200).ParaTextoSimples(10);

            Assert.Equal("aaaaaaaaa…", texto);
            Assert.Equal(10, texto.Length);
        }
    }
}
