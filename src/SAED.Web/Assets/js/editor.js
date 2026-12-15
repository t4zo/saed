// Editor de questões (Quill). Só é carregado nas telas que mostram ou editam questões.
//
// <div data-editor="completo|simples|leitura" data-editor-campo="#Enunciado"></div>
// O conteúdo (Delta do Quill em JSON) vem do campo oculto indicado e volta para ele
// quando o formulário é enviado.
import Quill from "quill";
import QuillResize from "quill-resize-module";

Quill.register("modules/resize", QuillResize);

const barraCompleta = [
    ["bold", "italic", "underline", "strike"],
    ["blockquote", "code-block"],
    [{ header: 1 }, { header: 2 }],
    [{ list: "ordered" }, { list: "bullet" }],
    [{ script: "sub" }, { script: "super" }],
    [{ indent: "-1" }, { indent: "+1" }],
    [{ direction: "rtl" }],
    [{ size: ["small", false, "large", "huge"] }],
    [{ header: [1, 2, 3, 4, 5, 6, false] }],
    ["link", "image", "video"],
    [{ color: [] }, { background: [] }],
    [{ font: [] }],
    [{ align: [] }],
    ["clean"],
];

const configuracoes = {
    completo: { theme: "snow", modules: { toolbar: barraCompleta, resize: {} } },
    simples: { theme: "snow" },
    leitura: { theme: "snow", modules: { toolbar: false }, readOnly: true },
};

// Nomes em português para os botões e listas da barra (o Quill não dá nome às listas).
const nomes = {
    bold: "Negrito",
    italic: "Itálico",
    underline: "Sublinhado",
    strike: "Tachado",
    blockquote: "Citação",
    "code-block": "Bloco de código",
    header: { 1: "Título 1", 2: "Título 2", lista: "Nível do título" },
    list: { ordered: "Lista numerada", bullet: "Lista com marcadores" },
    script: { sub: "Subscrito", super: "Sobrescrito" },
    indent: { "-1": "Diminuir recuo", "+1": "Aumentar recuo" },
    direction: "Texto da direita para a esquerda",
    size: { lista: "Tamanho do texto" },
    link: "Inserir link",
    image: "Inserir imagem",
    video: "Inserir vídeo",
    color: { lista: "Cor do texto" },
    background: { lista: "Cor de fundo" },
    font: { lista: "Fonte" },
    align: { lista: "Alinhamento" },
    clean: "Limpar formatação",
};

function nomearBarra(barra) {
    if (!barra) return;
    for (const controle of barra.querySelectorAll("button, .ql-picker")) {
        const formato = [...controle.classList].find((c) => c.startsWith("ql-") && c !== "ql-picker" && !c.startsWith("ql-color-picker") && !c.startsWith("ql-icon-picker"))?.slice(3);
        const nome = nomes[formato];
        if (!nome) continue;
        if (controle.matches(".ql-picker")) {
            const rotulo = controle.querySelector(".ql-picker-label");
            if (nome.lista) rotulo?.setAttribute("aria-label", nome.lista);
        } else {
            const texto = typeof nome === "string" ? nome : nome[controle.value];
            if (texto) {
                controle.setAttribute("aria-label", texto);
                controle.title = texto;
            }
        }
    }
}

function lerDelta(campo) {
    if (!campo?.value) return [];
    try {
        return JSON.parse(campo.value);
    } catch {
        // Conteúdo antigo salvo como texto simples.
        return [{ insert: `${campo.value}\n` }];
    }
}

for (const elemento of document.querySelectorAll("[data-editor]")) {
    const tipo = elemento.dataset.editor;
    const campo = document.querySelector(elemento.dataset.editorCampo);
    const quill = new Quill(elemento, configuracoes[tipo] ?? configuracoes.simples);
    quill.setContents(lerDelta(campo), "silent");

    if (tipo === "leitura") {
        // Texto da questão, não um campo de digitação: sai da ordem de tabulação e é lido normalmente.
        quill.root.removeAttribute("contenteditable");
        quill.root.removeAttribute("role");
        quill.root.tabIndex = -1;
        continue;
    }

    nomearBarra(quill.getModule("toolbar")?.container);

    if (elemento.dataset.rotulo) {
        quill.root.setAttribute("aria-label", elemento.dataset.rotulo);
    }
    quill.root.setAttribute("aria-multiline", "true");
    quill.root.setAttribute("role", "textbox");

    campo?.form?.addEventListener("submit", () => {
        campo.value = JSON.stringify(quill.getContents());
    });
}
