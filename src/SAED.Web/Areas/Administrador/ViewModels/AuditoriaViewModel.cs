using SAED.Core.Entities;
using System;
using System.Collections.Generic;

namespace SAED.Web.Areas.Administrador.ViewModels
{
    public class AuditoriaViewModel
    {
        public const int TamanhoPagina = 50;

        public DateOnly? De { get; set; }
        public DateOnly? Ate { get; set; }
        public string? Usuario { get; set; }
        public string? Entidade { get; set; }
        public string? Acao { get; set; }
        public string? Chave { get; set; }
        public int Pagina { get; set; } = 1;

        public IList<RegistroAuditoria> Registros { get; set; } = new List<RegistroAuditoria>();
        public bool TemProxima { get; set; }
        public IList<string> Entidades { get; set; } = new List<string>();

        public record Campo(string Nome, string? Antes, string? Depois);

        // Nomes das tabelas do Identity e das associações, como aparecem para quem usa o sistema.
        public static string NomeDaEntidade(string entidade) => entidade switch
        {
            "ApplicationUser" => "Usuário",
            "ApplicationRole" => "Grupo",
            "IdentityUserRole" => "Grupo do usuário",
            "IdentityRoleClaim" => "Permissão do grupo",
            "IdentityUserClaim" => "Permissão do usuário",
            "AvaliacaoDisciplinaEtapa" => "Disciplina e etapa da avaliação",
            "AvaliacaoQuestao" => "Questão da avaliação",
            "UsuarioEscola" => "Escola do usuário",
            "CodigoAcesso" => "Código de acesso",
            _ => entidade,
        };
    }
}
