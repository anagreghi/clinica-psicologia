// Funções chamadas pelo C# (IJSRuntime). Ficam neste arquivo, e não num <script> dentro do index.html,
// porque a Content-Security-Policy do site só aceita scripts vindos de arquivos do próprio site.

// rola até uma seção
window.rolarPara = function (id) {
    var el = document.getElementById(id);
    if (el) el.scrollIntoView({ behavior: "smooth", block: "start" });
};
