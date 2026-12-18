using System.Collections.Generic;

namespace SAED.Web.Areas.Administrador.ViewModels
{
    // Duas listas (disponíveis e escolhidos) da partial _ListaDupla. Campo é o nome enviado
    // no formulário com os itens escolhidos. Sem Rotulos, o valor enviado é o próprio texto;
    // com Rotulos (valor → texto), mostra o texto e envia o valor (ids de escolas, por exemplo).
    public record ListaDuplaViewModel(string Campo, string Titulo, IEnumerable<string>? Todos, IEnumerable<string>? Escolhidos,
        IReadOnlyDictionary<string, string>? Rotulos = null)
    {
        public string Rotulo(string valor) => Rotulos is not null && Rotulos.TryGetValue(valor, out var rotulo) ? rotulo : valor;
    }
}
