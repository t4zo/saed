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
        public async Task<IActionResult> R302()
        {
            var avaliacao = HttpContext.Session.Get<Avaliacao>(SessionConstants.Avaliacao);

            var respostas = await CarregarRespostasAsync(avaliacao.Id);
            var contador = new ContadorRespostas(respostas);

            var descritores = respostas.Select(x => x.Alternativa.Questao.Descritor).Distinct().ToList();
            var distritos = respostas.Select(x => x.Aluno.Turma.Sala.Escola.Distrito).Distinct().ToList();

            var qtdTotalQuestoes = contador.Questoes();

            var r302ViewModel = new R302ViewModel
            {
                QtdTotalQuestoes = qtdTotalQuestoes
            };

            var distritosViewModel = new List<DistritoViewModel>();
            var descritoresViewModel = new List<DescritorViewModel>();
            foreach (var distrito in distritos)
            {
                foreach (var descritor in descritores)
                {
                    var qtdAlunos = contador.Alunos(distritoId: distrito.Id);

                    var qtdQuestoes = contador.Questoes(descritorId: descritor.Id);

                    var qtdRespostasCorretas = contador.Corretas(distritoId: distrito.Id, descritorId: descritor.Id);

                    var distritoViewModel = new DistritoViewModel
                    {
                        Distrito = distrito,
                        Descritor = descritor,
                        QtdAlunos = qtdAlunos
                    };
                    distritosViewModel.Add(distritoViewModel);

                    var descritorViewModel = new DescritorViewModel
                    {
                        Descritor = descritor,
                        Distrito = distrito,
                        QtdQuestoes = qtdQuestoes,
                        QtdRespostasCorretas = qtdRespostasCorretas
                    };
                    descritoresViewModel.Add(descritorViewModel);

                    r302ViewModel.ResultadoDistritosViewModel.Add(new ResultadoDistritoViewModel
                    {
                        DistritoViewModel = distritoViewModel,
                        DescritorViewModel = descritorViewModel
                    });
                }
            }

            r302ViewModel.DistritosViewModel = distritosViewModel;
            r302ViewModel.DescritoresViewModel = descritoresViewModel;

            return View(r302ViewModel);
        }
    }
}