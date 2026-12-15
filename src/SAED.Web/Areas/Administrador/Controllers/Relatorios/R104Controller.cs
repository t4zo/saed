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
        public async Task<IActionResult> R104()
        {
            var avaliacao = HttpContext.Session.Get<Avaliacao>(SessionConstants.Avaliacao);

            var respostas = await CarregarRespostasAsync(avaliacao.Id);
            var contador = new ContadorRespostas(respostas);

            var disciplinas = respostas.Select(x => x.Alternativa.Questao.Descritor.Tema.Disciplina).Distinct().ToList();
            var escolas = respostas.Select(x => x.Aluno.Turma.Sala.Escola).Distinct().ToList();

            var qtdTotalQuestoes = contador.Questoes();

            var r104ViewModel = new R104ViewModel
            {
                QtdTotalQuestoes = qtdTotalQuestoes
            };

            var escolasViewModel = new List<EscolaViewModel>();
            var disciplinasViewModel = new List<DisciplinaViewModel>();
            foreach (var escola in escolas)
            {
                foreach (var disciplina in disciplinas)
                {
                    var qtdAlunos = contador.Alunos(escolaId: escola.Id);

                    var qtdQuestoes = contador.Questoes(disciplinaId: disciplina.Id);

                    var qtdRespostasCorretas = contador.Corretas(disciplinaId: disciplina.Id);

                    var escolaViewModel = new EscolaViewModel
                    {
                        Escola = escola,
                        Disciplina = disciplina,
                        QtdAlunos = qtdAlunos
                    };
                    escolasViewModel.Add(escolaViewModel);

                    var disciplinaViewModel = new DisciplinaViewModel
                    {
                        Disciplina = disciplina,
                        Escola = escola,
                        QtdQuestoes = qtdQuestoes,
                        QtdRespostasCorretas = qtdRespostasCorretas
                    };
                    disciplinasViewModel.Add(disciplinaViewModel);

                    r104ViewModel.ResultadoEscolasViewModel.Add(new ResultadoEscolaViewModel
                    {
                        EscolaViewModel = escolaViewModel,
                        DisciplinaViewModel = disciplinaViewModel
                    });
                }
            }

            r104ViewModel.EscolasViewModel = escolasViewModel;
            r104ViewModel.DisciplinasViewModel = disciplinasViewModel;

            return View(r104ViewModel);
        }
    }
}