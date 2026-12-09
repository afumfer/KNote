// The graph of a note (KNote Atlas, stage 3b, B15): its text (RelationGraphRules.ToMermaid, whose notes are n0, n1...) drawn by
// kntMermaid.js (the theme, securityLevel "strict"), and each note of the drawing opening its note when clicked (or Enter). Without
// Mermaid's own "click" (it needs securityLevel "loose"): the notes are found in the drawing by their id, which Mermaid writes as
// "...flowchart-n3-3". Shared by both apps: the web app's graph window (NoteGraph.razor) calls render; ClientWin's graph window loads it
// with data-knt-graph and gets the note clicked as a message of WebView2 ("open:n3"). A classic script, not a module, as kntMermaid.js.
//
// Zoom: fitted, the drawing is as wide as its place, also bigger than its own size (at most MaxFitScale times: a graph of two notes is
// not drawn with huge letters), and follows the width of the window (CSS: Mermaid draws it at most at its own size, which in a maximized
// window left the sides empty). zoom makes it bigger or smaller than that, or fits it again (Fit); Ctrl + mouse wheel on the drawing does
// the same. Drawn again, it starts fitted.
(function () {
    var NodeId = /(?:^|-)flowchart-(n\d+)-\d+$/;
    var Step = 1.25;
    var MinScale = 0.1;
    var MaxScale = 4;
    var MaxFitScale = 2;

    function keyOf(node) {
        var match = NodeId.exec(node.id || "");
        return match ? match[1] : null;
    }

    // Each note of the drawings under root calls open with its key.
    function hook(root, open) {
        Array.prototype.forEach.call(root.querySelectorAll("g.node"), function (node) {
            var key = keyOf(node);
            if (!key)
                return;
            node.style.cursor = "pointer";
            node.setAttribute("tabindex", "0");
            node.setAttribute("role", "link");
            node.addEventListener("click", function () { open(key); });
            node.addEventListener("keydown", function (e) {
                if (e.key === "Enter")
                    open(key);
            });
        });
    }

    // The drawing under root (the document or the web app's element) and what scrolls it: the web app's element; in ClientWin, the
    // pre of the drawing (KntDiagrams.GraphPage gives it the window).
    function svgOf(root) {
        return (root || document).querySelector("pre.mermaid svg");
    }

    function scrollerOf(root) {
        if (root && root !== document)
            return root;
        return document.querySelector("pre.mermaid") || document.scrollingElement || document.documentElement;
    }

    // The width of the drawing at its own size (its viewBox).
    function naturalWidth(svg) {
        var box = svg.viewBox && svg.viewBox.baseVal;
        return box && box.width > 0 ? box.width : svg.getBoundingClientRect().width;
    }

    // Fitted: as wide as its place, up to MaxFitScale times its own size; centred while it fits and, when it is wider than its place,
    // from the left (a centred flex box cuts what overflows on the left).
    function fit(svg) {
        svg.style.display = "block";
        svg.style.margin = "0 auto";
        svg.style.width = "100%";
        svg.style.maxWidth = Math.round(naturalWidth(svg) * MaxFitScale) + "px";
        svg.style.height = "auto";
        svg.removeAttribute("data-knt-scale");
    }

    function place(root) {
        var svg = svgOf(root);
        if (svg)
            fit(svg);
    }

    // step: 1 bigger, -1 smaller, 0 fitted. Keeps in view the point of the drawing that was in the middle.
    function zoom(root, step) {
        var svg = svgOf(root);
        if (!svg)
            return false;
        var scroller = scrollerOf(root);
        var centreX = (scroller.scrollLeft + scroller.clientWidth / 2) / Math.max(1, scroller.scrollWidth);
        var centreY = (scroller.scrollTop + scroller.clientHeight / 2) / Math.max(1, scroller.scrollHeight);

        if (step === 0)
            fit(svg);
        else {
            var natural = naturalWidth(svg);
            var scale = parseFloat(svg.getAttribute("data-knt-scale")) || svg.getBoundingClientRect().width / Math.max(1, natural);
            scale = Math.min(MaxScale, Math.max(MinScale, step > 0 ? scale * Step : scale / Step));
            svg.setAttribute("data-knt-scale", scale);
            svg.style.maxWidth = "none";
            svg.style.width = Math.round(natural * scale) + "px";
        }

        scroller.scrollLeft = centreX * scroller.scrollWidth - scroller.clientWidth / 2;
        scroller.scrollTop = centreY * scroller.scrollHeight - scroller.clientHeight / 2;
        return true;
    }

    // Ctrl + mouse wheel on target zooms the drawing under root instead of the page (once per target).
    function hookWheel(target, root) {
        if (target.kntGraphWheel)
            return;
        target.kntGraphWheel = true;
        target.addEventListener("wheel", function (e) {
            if (!e.ctrlKey || !svgOf(root))
                return;
            e.preventDefault();
            zoom(root, e.deltaY < 0 ? 1 : -1);
        }, { passive: false });
    }

    window.kntRelationGraph = {
        // Draws in element the graph whose text is source, replacing what it had. A note clicked calls the method OpenNote of dotNetRef
        // with its key. Resolves to whether it could be drawn (if not, its text is shown).
        render: function (element, source, libraryUrl, dotNetRef) {
            element.textContent = "";
            var pre = document.createElement("pre");
            pre.className = "mermaid";
            pre.textContent = source;
            element.appendChild(pre);
            hookWheel(element, element);
            return window.kntMermaid.render(element, libraryUrl).then(function () {
                place(element);
                hook(element, function (key) { dotNetRef.invokeMethodAsync("OpenNote", key); });
                return !!svgOf(element);
            });
        },

        // The drawing under root (an element, or the document) bigger (1), smaller (-1) or fitted (0). Whether there is one.
        zoom: zoom
    };

    // Loaded with data-knt-graph (ClientWin): draws the graph of the page by itself (its Content-Security-Policy doesn't allow an inline
    // script) and posts the note clicked to the app.
    var current = document.currentScript;
    if (current && current.hasAttribute("data-knt-graph")) {
        var renderPage = function () {
            hookWheel(document, document);
            window.kntMermaid.render().then(function () {
                place(document);
                hook(document, function (key) {
                    if (window.chrome && window.chrome.webview)
                        window.chrome.webview.postMessage("open:" + key);
                });
            }).catch(function (e) { console.error(e); });
        };
        if (document.readyState === "loading")
            document.addEventListener("DOMContentLoaded", renderPage);
        else
            renderPage();
    }
})();
