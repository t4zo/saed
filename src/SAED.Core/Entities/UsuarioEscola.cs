using SAED.Core.Interfaces;

namespace SAED.Core.Entities
{
    // Escola a que um usuário (diretor, coordenador) está vinculado. Quem tem algum vínculo só
    // vê dados dessas escolas no painel, nos relatórios e na lista de alunos; quem não tem
    // nenhum vê o município inteiro, como antes.
    public class UsuarioEscola : IManyToMany
    {
        public int UserId { get; set; }
        public int EscolaId { get; set; }
        public Escola Escola { get; set; } = null!;
    }
}
