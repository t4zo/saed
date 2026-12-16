// Script de todas as páginas. Não há JavaScript nas views: os comportamentos são ligados
// por atributos data-*, o que permite uma Content-Security-Policy sem 'unsafe-inline'.
import UIkit from "uikit";
import Icons from "uikit/dist/js/uikit-icons";
import { iniciarListasDuplas } from "./lista-dupla.js";
import { iniciarTabelas } from "./tabelas.js";

UIkit.use(Icons);
window.UIkit = UIkit;

const ao = (evento, seletor, acao) =>
    document.addEventListener(evento, (e) => {
        const alvo = e.target.closest?.(seletor);
        if (alvo) acao(alvo, e);
    });

// <button data-confirmar="Remover?">: pede confirmação antes de enviar o formulário ou seguir o link.
// Atributo vazio (a view só pede confirmação em alguns casos) não abre diálogo.
ao("click", "[data-confirmar]", (botao, e) => {
    const pergunta = botao.dataset.confirmar;
    if (pergunta && !window.confirm(pergunta)) e.preventDefault();
});

// <button data-imprimir>
ao("click", "[data-imprimir]", (_, e) => {
    e.preventDefault();
    window.print();
});

// <select data-auto-enviar data-limpar="#temaId,#descritorId">: filtros que enviam o formulário ao mudar.
ao("change", "[data-auto-enviar]", (campo) => {
    for (const seletor of (campo.dataset.limpar ?? "").split(",").filter(Boolean)) {
        const dependente = document.querySelector(seletor);
        if (dependente) dependente.selectedIndex = -1;
    }
    campo.form?.requestSubmit();
});

// <select data-cascata-url="/api/v1/salas?escolaId={valor}" data-cascata-alvo="#Salas" data-cascata-limpar="#TurmaId">
// Ao escolher um item, carrega as opções do campo seguinte e zera os que dependem dele.
ao("change", "[data-cascata-url]", async (campo) => {
    const alvo = document.querySelector(campo.dataset.cascataAlvo);
    const url = campo.dataset.cascataUrl
        .replace("{valor}", encodeURIComponent(campo.value))
        .replace(/\{(#[\w-]+)\}/g, (_, seletor) => encodeURIComponent(document.querySelector(seletor)?.value ?? ""));
    const dependentes = [alvo, ...(campo.dataset.cascataLimpar ?? "").split(",").filter(Boolean).map((s) => document.querySelector(s))]
        .filter(Boolean);

    for (const dependente of dependentes) {
        dependente.replaceChildren(new Option("---------", ""));
        dependente.disabled = true;
        dependente.dispatchEvent(new Event("change", { bubbles: true }));
    }
    if (!campo.value) return;

    alvo.setAttribute("aria-busy", "true");
    try {
        const resposta = await fetch(url, {
            headers: { Accept: "application/json" },
        });
        if (!resposta.ok) throw new Error(resposta.statusText);
        // A API serializa a lista ela mesma, então a resposta pode vir como texto JSON dentro de JSON.
        let itens = await resposta.json();
        if (typeof itens === "string") itens = JSON.parse(itens);
        for (const item of itens) {
            alvo.append(new Option(item.Nome ?? item.nome, item.Id ?? item.id));
        }
        if (itens.length === 0) {
            // Lista vazia não é erro: diz o motivo no próprio campo, que fica desabilitado.
            alvo.options[0].textContent = alvo.dataset.cascataVazio ?? "Nenhuma opção disponível";
        } else {
            alvo.disabled = false;
        }
    } catch {
        UIkit.notification({
            message: "Não foi possível carregar as opções. Tente de novo; se continuar, atualize a página.",
            status: "danger",
            pos: "top-center",
        });
    } finally {
        alvo.removeAttribute("aria-busy");
    }
});

// <input data-mascara="cpf">: formata enquanto digita.
const mascaras = {
    cpf: (digitos) =>
        digitos
            .slice(0, 11)
            .replace(/^(\d{3})(\d)/, "$1.$2")
            .replace(/^(\d{3})\.(\d{3})(\d)/, "$1.$2.$3")
            .replace(/\.(\d{3})(\d{1,2})$/, ".$1-$2"),
};
ao("input", "[data-mascara]", (campo) => {
    const mascara = mascaras[campo.dataset.mascara];
    if (mascara) campo.value = mascara(campo.value.replace(/\D/g, ""));
});

// <div data-marcar-um>: caixas de seleção que se comportam como rádio (só uma marcada).
ao("change", "[data-marcar-um] input[type=checkbox]", (caixa) => {
    if (!caixa.checked) return;
    for (const outra of caixa.closest("[data-marcar-um]").querySelectorAll("input[type=checkbox]")) {
        if (outra !== caixa) outra.checked = false;
    }
});

// <button data-habilitar-com="#AlunoId">: só fica ativo quando o campo tem valor (ou um rádio está marcado).
function atualizarHabilitados() {
    for (const botao of document.querySelectorAll("[data-habilitar-com]")) {
        const campos = [...document.querySelectorAll(botao.dataset.habilitarCom)];
        botao.disabled = !campos.some((c) => (c.type === "radio" || c.type === "checkbox" ? c.checked : c.value !== ""));
    }
}
document.addEventListener("change", atualizarHabilitados);

// Evita envio duplo: o botão fica ocupado até a próxima página carregar.
document.addEventListener("submit", (e) => {
    if (e.defaultPrevented || e.target.method?.toLowerCase() !== "post") return;
    const botao = e.submitter;
    if (botao) {
        setTimeout(() => {
            botao.disabled = true;
            botao.setAttribute("aria-busy", "true");
        });
    }
});
window.addEventListener("pageshow", (e) => {
    // Voltar pelo histórico restaura a página com o botão desabilitado.
    if (e.persisted) {
        for (const botao of document.querySelectorAll("button[aria-busy=true]")) {
            botao.disabled = false;
            botao.removeAttribute("aria-busy");
        }
        atualizarHabilitados();
    }
});

const iniciar = () => {
    atualizarHabilitados();
    iniciarListasDuplas();
    iniciarTabelas();
};
if (document.readyState === "loading") {
    document.addEventListener("DOMContentLoaded", iniciar);
} else {
    iniciar();
}
