using System.Collections.Generic;

namespace SAED.Web.Areas.Administrador.ViewModels
{
    // Duas listas (disponíveis e escolhidos) da partial _ListaDupla. Campo é o nome enviado
    // no formulário com os itens escolhidos.
    public record ListaDuplaViewModel(string Campo, string Titulo, IEnumerable<string> Todos, IEnumerable<string> Escolhidos);
}
