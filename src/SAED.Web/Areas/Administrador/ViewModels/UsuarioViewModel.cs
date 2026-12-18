using Microsoft.AspNetCore.Identity;
using System.Collections.Generic;

namespace SAED.Web.Areas.Administrador.ViewModels
{
    public class UsuarioViewModel
    {
        public IdentityUser<int> Usuario { get; set; } = null!;
        public string? Password { get; set; }
        public IList<string> RolesEscolhidas { get; set; } = new List<string>();
        public IList<string> PermissoesEscolhidas { get; set; } = new List<string>();
        // Ids das escolas a que o usuário fica restrito (diretor, por exemplo). Vazio: todas.
        public IList<string> EscolasEscolhidas { get; set; } = new List<string>();
    }
}