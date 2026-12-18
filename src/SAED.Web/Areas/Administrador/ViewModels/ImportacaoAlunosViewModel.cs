using SAED.Web.Services;

namespace SAED.Web.Areas.Administrador.ViewModels
{
    public class ImportacaoAlunosViewModel
    {
        public ImportadorAlunos.Resultado? Resultado { get; set; }
        // Linhas válidas da prévia, em JSON, devolvidas na confirmação (e validadas de novo).
        public string? Dados { get; set; }
    }
}
