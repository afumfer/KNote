namespace KntWebView
{
    /// <summary>
    /// The Mermaid diagrams of a note's HTML (the &lt;pre class="mermaid"&gt; Markdig writes for a ```mermaid block),
    /// drawn by mermaid.min.js and kntMermaid.js (the web app's copy, in Client/wwwroot/lib/mermaid). Drawing them
    /// needs scripts, which a note's HTML (written by users) doesn't run otherwise: the page that has them gets a
    /// Content-Security-Policy that only allows the scripts served from DiagramsHost, so none of the note's own
    /// could run even if one got past the HTML sanitizer.
    /// </summary>
    public static class KntDiagrams
    {
        /// <summary>The virtual host (WebView2's folder mapping) that serves the diagrams' scripts.</summary>
        public const string DiagramsHost = "knote.diagrams";

        /// <summary>Whether html has diagrams to draw.</summary>
        public static bool HasDiagrams(string? html) =>
            html != null && html.Contains("class=\"mermaid\"", StringComparison.Ordinal);

        /// <summary>
        /// The page that shows html with its diagrams drawn: the Content-Security-Policy first (a &lt;meta&gt; only
        /// applies to what comes after it) and the scripts last, once the diagrams' blocks are in the document.
        /// kntMermaid.js draws them itself (data-knt-render): the policy doesn't allow an inline script to call it.
        /// </summary>
        public static string Page(string html) =>
            $"<meta http-equiv=\"Content-Security-Policy\" content=\"script-src https://{DiagramsHost}/; object-src 'none'; base-uri 'none'\">"
            + html
            + $"<script src=\"https://{DiagramsHost}/mermaid.min.js\"></script>"
            + $"<script src=\"https://{DiagramsHost}/kntMermaid.js\" data-knt-render></script>";

        /// <summary>
        /// The page of the graph of a note (KNote Atlas, stage 3b, B15): its text for Mermaid (RelationGraphRules.ToMermaid) drawn by
        /// kntRelationGraph.js, which posts the note clicked to the host as a message of WebView2 («open:n3»). The same policy as the
        /// notes with diagrams; style: the host's style sheet (light or dark), before the drawing. GraphLayout, after it, gives the whole
        /// window to the drawing (the notes' style sheet keeps the text at most 900 wide and draws a pre as a grey box with its own scroll):
        /// only the drawing scrolls.
        /// </summary>
        public static string GraphPage(string mermaidText, string? style = null) =>
            $"<meta http-equiv=\"Content-Security-Policy\" content=\"script-src https://{DiagramsHost}/; object-src 'none'; base-uri 'none'\">"
            + (style ?? "")
            + GraphLayout
            + $"<pre class=\"mermaid\">{System.Net.WebUtility.HtmlEncode(mermaidText ?? "")}</pre>"
            + $"<script src=\"https://{DiagramsHost}/mermaid.min.js\"></script>"
            + $"<script src=\"https://{DiagramsHost}/kntMermaid.js\"></script>"
            + $"<script src=\"https://{DiagramsHost}/kntRelationGraph.js\" data-knt-graph></script>";

        private const string GraphLayout =
            "<style>html, body { height: 100%; margin: 0; } body { max-width: none; padding: 0; overflow: hidden; }"
            + " pre.mermaid { box-sizing: border-box; height: 100%; margin: 0; padding: 8px; overflow: auto; background: transparent;"
            + " border: 0; border-radius: 0; }</style>";
    }
}
