using SAED.Core.Entities;
using SAED.Web.Areas.Administrador.ViewModels;
using SAED.Web.Areas.Aplicador.ViewModels;
using System.Collections.Generic;
using System.Linq;

namespace SAED.Web.Mappings
{
    // Substitui o AutoMapper (as versões novas exigem licença comercial e eram só 3 mapeamentos).
    public static class QuestaoMappings
    {
        public static QuestaoViewModel ToViewModel(this Questao questao)
        {
            return new QuestaoViewModel
            {
                Id = questao.Id,
                DescritorId = questao.DescritorId,
                Descritor = questao.Descritor,
                EtapaId = questao.EtapaId,
                Item = questao.Item,
                Descricao = questao.Descricao,
                Enunciado = questao.Enunciado,
                Habilitada = questao.Habilitada,
                Alternativas = questao.Alternativas?.ToList() ?? new List<Alternativa>()
            };
        }

        public static Questao ToEntity(this QuestaoViewModel viewModel)
        {
            return new Questao
            {
                Id = viewModel.Id,
                DescritorId = viewModel.DescritorId,
                Descritor = viewModel.Descritor,
                EtapaId = viewModel.EtapaId,
                Item = viewModel.Item,
                Descricao = viewModel.Descricao,
                Enunciado = viewModel.Enunciado,
                Habilitada = viewModel.Habilitada,
                Alternativas = viewModel.Alternativas?.ToList() ?? new List<Alternativa>()
            };
        }

        public static RespostaViewModel ToRespostaViewModel(this Questao questao)
        {
            return new RespostaViewModel { QuestaoId = questao.Id };
        }
    }
}
