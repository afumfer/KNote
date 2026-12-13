using KNote.Model;

namespace KNote.Tests;

/// <summary>The citations of notes as links (NoteCitationLinker, D14): only in text, on the HTML already made safe.</summary>
[TestClass]
public class NoteCitationLinkerTests
{
    private static string Url(int number) => $"notes/view/{number}";

    private static string Link(string html) => NoteCitationLinker.Link(html, Url);

    private static string Linked(int number) =>
        $"<a class=\"knt-note-link\" href=\"notes/view/{number}\" data-note-number=\"{number}\">#{number}</a>";

    [TestMethod]
    [DataRow("<p>See #123.</p>", "<p>See {0}.</p>")]
    [DataRow("#123", "{0}")]
    [DataRow("<p>#123</p>", "<p>{0}</p>")]
    [DataRow("(#123)", "({0})")]
    [DataRow("#123, and more", "{0}, and more")]
    [DataRow("<li>at the end #123</li>", "<li>at the end {0}</li>")]
    public void Link_ACitationInTheText_BecomesALink(string html, string expected) =>
        Assert.AreEqual(string.Format(expected, Linked(123)), Link(html));

    [TestMethod]
    public void Link_SeveralCitations_AreAllLinked() =>
        Assert.AreEqual($"<p>{Linked(1)} and {Linked(22)}</p>", Link("<p>#1 and #22</p>"));

    [TestMethod]
    [DataRow("<p>#urgent #123abc #12-3 C#123 #0 #012 ##123</p>")]
    [DataRow("<p>x/#123 and &#123; and &#x23;</p>")]
    [DataRow("<code>#123</code>")]
    [DataRow("<pre><code>a #123</code></pre>")]
    [DataRow("<pre class=\"mermaid\">graph TD; A[#123]</pre>")]
    [DataRow("<a href=\"https://example.com\">ticket #123</a>")]
    [DataRow("<a href=\"https://example.com/#123\">a link</a>")]
    [DataRow("<h2 id=\"#123\" title=\"> #123\">Title</h2>")]
    [DataRow("<!-- #123 -->")]
    [DataRow("")]
    public void Link_WhatIsNotACitation_StaysAsItIs(string html) =>
        Assert.AreEqual(html, Link(html));

    [TestMethod]
    public void Link_AfterAnElementSkipped_GoesOn() =>
        Assert.AreEqual($"<code>#1</code> {Linked(2)}", Link("<code>#1</code> #2"));

    [TestMethod]
    public void Link_InsideElementsThatAreNotSkipped_Works() =>
        Assert.AreEqual($"<p><strong>{Linked(5)}</strong></p>", Link("<p><strong>#5</strong></p>"));

    [TestMethod]
    public void Link_Null_StaysNull() => Assert.IsNull(Link(null!));

    [TestMethod]
    public void DesktopUrl_IsReadBack()
    {
        Assert.IsTrue(NoteCitationLinker.TryGetDesktopNumber(NoteCitationLinker.DesktopUrl(123), out var number));
        Assert.AreEqual(123, number);
        Assert.IsFalse(NoteCitationLinker.TryGetDesktopNumber("https://example.com", out _));
        Assert.IsFalse(NoteCitationLinker.TryGetDesktopNumber("knt-note:abc", out _));
        Assert.IsFalse(NoteCitationLinker.TryGetDesktopNumber(null!, out _));
        StringAssert.Contains(NoteCitationLinker.LinkForDesktop("#7"), "href=\"knt-note:7\"");
    }

    // The mark of the citations of a repository (NOTE_CITATION_MARK): "#" or a few letters and "#".

    [TestMethod]
    [DataRow("#", true)]
    [DataRow("KN#", true)]
    [DataRow("kn#", true)]
    [DataRow(" KNOT# ", true)]
    [DataRow("KNOTE#", false)]
    [DataRow("KN", false)]
    [DataRow("K1#", false)]
    [DataRow("K N#", false)]
    [DataRow("##", false)]
    [DataRow("", false)]
    [DataRow(null, false)]
    public void IsValidMark_IsTheMarkOrLettersAndTheMark(string? mark, bool valid) =>
        Assert.AreEqual(valid, NoteCitationLinker.IsValidMark(mark!));

    [TestMethod]
    [DataRow(" kn# ", "KN#")]
    [DataRow("#", "#")]
    [DataRow("KNOTE#", "#")]
    [DataRow(null, "#")]
    public void NormalizeMark_IsInCapitals_OrTheDefault(string? mark, string expected)
    {
        Assert.AreEqual(expected, NoteCitationLinker.NormalizeMark(mark!));
        Assert.AreEqual(expected + "N", NoteCitationLinker.Example(mark!));
    }

    [TestMethod]
    [DataRow("As said #46#781.", "#", "As said #46 #781.")]
    [DataRow("(#12#13#14)", "#", "(#12 #13 #14)")]
    [DataRow("KN#5kn#6 and #7#8", "KN#", "KN#5 kn#6 and #7#8")]
    [DataRow("#46 #781, C#12#13 and #0#1", "#", "#46 #781, C#12#13 and #0#1")]
    [DataRow(null, "#", "")]
    public void SeparateGlued_SeparatesOnlyCitationsWrittenTogether(string? text, string mark, string expected)
    {
        var separated = NoteCitationLinker.SeparateGlued(text!, mark);

        Assert.AreEqual(expected, separated);
        if (text == "As said #46#781.")
            CollectionAssert.AreEqual(new List<int> { 46, 781 }, NoteCitationLinker.Citations(separated));
    }

    [TestMethod]
    public void Link_WithAnotherMark_LinksOnlyItsCitations()
    {
        var html = NoteCitationLinker.Link("<p>KN#12, kn#13, #14, HU#15, AKN#16</p>", Url, "KN#");

        Assert.AreEqual("<p><a class=\"knt-note-link\" href=\"notes/view/12\" data-note-number=\"12\">KN#12</a>, " +
            "<a class=\"knt-note-link\" href=\"notes/view/13\" data-note-number=\"13\">kn#13</a>, #14, HU#15, AKN#16</p>", html);
    }

    [TestMethod]
    public void Link_WithTheDefaultMark_LeavesTheCitationsWithLetters() =>
        Assert.AreEqual($"<p>KN#12 {Linked(13)}</p>", Link("<p>KN#12 #13</p>"));

    [TestMethod]
    public void CitedNumbers_FollowTheMark()
    {
        const string text = "Redmine #4567 and KN#8, also kn#9 and KN#8 again.";

        CollectionAssert.AreEquivalent(new[] { 4567 }, NoteCitationLinker.CitedNumbers(text).ToArray());
        CollectionAssert.AreEquivalent(new[] { 8, 9 }, NoteCitationLinker.CitedNumbers(text, "KN#").ToArray());
        CollectionAssert.AreEqual(new[] { 8, 9, 8 }, NoteCitationLinker.Citations(text, "kn#"));
        CollectionAssert.AreEqual(new[] { 8 }, NoteCitationLinker.CitationsInHtml("<p>KN#8 #9 <code>KN#10</code></p>", "KN#"));
    }

    [TestMethod]
    [DataRow("[Redmine issue: #4567](https://redmine.example.com/issues/4567)")]
    [DataRow("![#12](https://example.com/a.png)")]
    [DataRow("See <https://example.com/#12>.")]
    [DataRow("[the plan (#12)](https://example.com/a_(b))")]
    public void Citations_InsideMarkdownLinks_AreNotCitations(string text) =>
        Assert.AreEqual(0, NoteCitationLinker.Citations(text).Count);

    [TestMethod]
    public void Citations_AroundAMarkdownLink_AreCitations() =>
        CollectionAssert.AreEqual(new[] { 1, 2 }, NoteCitationLinker.Citations("#1 [ticket #3](https://x.org/3) #2"));

    [TestMethod]
    public void ReplaceCitations_FollowsTheMark() =>
        Assert.AreEqual("#1 [5] KN#", NoteCitationLinker.ReplaceCitations("#1 KN#5 KN#", (n, _) => $"[{n}]", "KN#"));
}
