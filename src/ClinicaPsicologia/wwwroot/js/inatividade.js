// Avisa o C# quando a pessoa usa o painel (teclado, mouse, toque ou rolagem), no máximo uma vez a cada 20 s.
// O C# conta os 15 minutos parado e encerra a sessão com aviso.

const eventos = ["pointerdown", "keydown", "wheel", "touchstart", "scroll"];
let ultimoAviso = 0;
let ouvinte = null;

export function observar(dotnet) {
    parar();
    ouvinte = () => {
        const agora = Date.now();
        if (agora - ultimoAviso < 20000) return;
        ultimoAviso = agora;
        dotnet.invokeMethodAsync("RegistrarAtividade").catch(() => { });
    };
    for (const evento of eventos) window.addEventListener(evento, ouvinte, { passive: true, capture: true });
}

export function parar() {
    if (!ouvinte) return;
    for (const evento of eventos) window.removeEventListener(evento, ouvinte, { capture: true });
    ouvinte = null;
}
