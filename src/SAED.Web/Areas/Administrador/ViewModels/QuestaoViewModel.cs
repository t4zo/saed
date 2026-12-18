using SAED.Core.Entities;
using SAED.Core.Interfaces;
using System.Collections.Generic;

namespace SAED.Web.Areas.Administrador.ViewModels
{
    public class QuestaoViewModel : IEntity
    {
        public int DescritorId { get; set; }
        public Descritor Descritor { get; set; } = null!;
        public int EtapaId { get; set; }
        public string Item { get; set; } = string.Empty;
        public string? Descricao { get; set; }
        public string Enunciado { get; set; } = string.Empty;
        public bool Habilitada { get; set; }
        public IList<Alternativa> Alternativas { get; set; } = new List<Alternativa>();
        public int Id { get; set; }
    }
}