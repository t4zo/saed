using System;

namespace SAED.Core.Entities
{
    // Uma criação, alteração ou remoção feita por um usuário logado. Gravado pelo ApplicationDbContext
    // na mesma transação da mudança. Alteracoes é JSON: [{ "Campo", "Antes", "Depois" }].
    public class RegistroAuditoria
    {
        public const string Criacao = "Criação";
        public const string Alteracao = "Alteração";
        public const string Remocao = "Remoção";

        public long Id { get; set; }
        public DateTime Data { get; set; }
        public string Usuario { get; set; }
        public string Acao { get; set; }
        public string Entidade { get; set; }
        public string Chave { get; set; }
        public string Alteracoes { get; set; }
    }
}
