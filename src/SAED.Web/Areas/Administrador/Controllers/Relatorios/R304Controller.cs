using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SAED.Core.Constants;
using SAED.Core.Entities;
using SAED.Web.Areas.Administrador.ViewModels.Relatorios;
using SAED.Web.Extensions;
using SAED.Web.Filters;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace SAED.Web.Areas.Administrador.Controllers
{
    public partial class RelatoriosController
    {
        [RequerSelecao]
        public async Task<IActionResult> R304()
        {
            var avaliacao = HttpContext.Session.Get<Avaliacao>(SessionConstants.Avaliacao);

            var respostas = await CarregarRespostasAsync(avaliacao.Id);
            var contador = new ContadorRespostas(respostas);

            var descritores = respostas.Select(x => x.Alternativa.Questao.Descritor).Distinct().ToList();
            var escolas = respostas.Select(x => x.Aluno.Turma.Sala.Escola).Distinct().ToList();

            var qtdTotalQuestoes = contador.Questoes();

            var r304ViewModel = new R304ViewModel
            {
                QtdTotalQuestoes = qtdTotalQuestoes
            };

            var escolasViewModel = new List<EscolaViewModel>();
            var descritoresViewModel = new List<DescritorViewModel>();
            foreach (var escola in escolas)
            {
                foreach (var descritor in descritores)
                {
                    var qtdAlunos = contador.Alunos(escolaId: escola.Id);

                    var qtdQuestoes = contador.Questoes(descritorId: descritor.Id);

                    var qtdRespostasCorretas = contador.Corretas(escolaId: escola.Id, descritorId: descritor.Id);

                    var escolaViewModel = new EscolaViewModel
                    {
                        Escola = escola,
                        Descritor = descritor,
                        QtdAlunos = qtdAlunos
                    };
                    escolasViewModel.Add(escolaViewModel);

                    var descritorViewModel = new DescritorViewModel
                    {
                        Descritor = descritor,
                        Escola = escola,
                        QtdQuestoes = qtdQuestoes,
                        QtdRespostasCorretas = qtdRespostasCorretas
                    };
                    descritoresViewModel.Add(descritorViewModel);

                    r304ViewModel.ResultadoEscolasViewModel.Add(new ResultadoEscolaViewModel
                    {
                        EscolaViewModel = escolaViewModel,
                        DescritorViewModel = descritorViewModel
                    });
                }
            }

            r304ViewModel.EscolasViewModel = escolasViewModel;
            r304ViewModel.DescritoresViewModel = descritoresViewModel;

            return View(r304ViewModel);
        }
    }
}