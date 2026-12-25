// =====================================================================
//  Globo con el valor de lo que hay bajo el ratón (o el dedo).
//  Cualquier elemento con data-globo="título\nlínea\n{color}línea" lo enseña.
// =====================================================================
(function () {
    const domGlobo = document.createElement("div");
    domGlobo.className = "globo";
    domGlobo.hidden = true;
    let domActual = null, strActual = "";

    // Escribe las líneas (siempre como texto, nunca como HTML: los títulos vienen de YouTube)
    function FuncionPintar(strTexto) {
        domGlobo.replaceChildren(...strTexto.split("\n").map((strLinea, i) => {
            const domLinea = document.createElement(i === 0 ? "b" : "span");
            const arrColor = strLinea.match(/^\{(var\(--[\w-]+\))\}/);
            if (arrColor) {
                const domMuestra = document.createElement("i");
                domMuestra.style.background = arrColor[1];
                domLinea.append(domMuestra);
                strLinea = strLinea.slice(arrColor[0].length);
            }
            domLinea.append(strLinea);
            return domLinea;
        }));
    }

    function FuncionQuitar() { domGlobo.hidden = true; domActual = null; }

    function FuncionMover(e) {
        const dom = e.target.closest && e.target.closest("[data-globo]");
        if (!dom || !dom.dataset.globo) { if (domActual) FuncionQuitar(); return; }
        if (!domGlobo.isConnected) document.body.append(domGlobo);
        if (dom !== domActual || dom.dataset.globo !== strActual) {
            domActual = dom;
            strActual = dom.dataset.globo;
            FuncionPintar(strActual);
            domGlobo.hidden = false;
        }
        // Junto al puntero, sin salirse de la ventana
        const iAncho = domGlobo.offsetWidth, iAlto = domGlobo.offsetHeight;
        const x = Math.min(Math.max(8, e.clientX - iAncho / 2), document.documentElement.clientWidth - iAncho - 8);
        const y = e.clientY - iAlto - 16 < 8 ? e.clientY + 20 : e.clientY - iAlto - 16;
        domGlobo.style.transform = `translate(${Math.round(x)}px, ${Math.round(y)}px)`;
    }

    document.addEventListener("pointermove", FuncionMover, { passive: true });
    document.addEventListener("pointerdown", FuncionMover, { passive: true });
    document.addEventListener("scroll", FuncionQuitar, { passive: true, capture: true });
    document.addEventListener("keydown", e => { if (e.key === "Escape") FuncionQuitar(); });
    document.documentElement.addEventListener("pointerleave", FuncionQuitar);
})();
