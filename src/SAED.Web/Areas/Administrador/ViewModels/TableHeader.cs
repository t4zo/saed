namespace SAED.Web.Areas.Administrador.ViewModels
{
    public class TableHeader
    {
        public string Header { get; set; } = string.Empty;
        public string Controller { get; set; } = string.Empty;
        public string Action { get; set; } = string.Empty;
        public string? CurrentFilter { get; set; }
        public bool CantAdd { get; set; }

        // Listagens paginadas no servidor têm a própria busca no formulário de filtros.
        public bool SemBusca { get; set; }

        // Botão a mais ao lado de "Adicionar" (ex.: importar planilha), com a mesma permissão de criar.
        public string? ExtraController { get; set; }
        public string? ExtraIcone { get; set; }
        public string? ExtraRotulo { get; set; }
    }
}