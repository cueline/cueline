namespace Cueline;

/// <summary>
/// Something on screen that must not reach the film: an e-mail address, a token, a customer's name.
/// Covered where it is drawn — in the page, or by a window over the desktop — so the raw pixels are
/// never recorded, photographed for the guide or cut into an inset.
/// <code>
/// Step.Do(() => Profile.OpenAsync())
///     .Cue("en", "Your profile shows the address we write to.")
///     .Redact(() => Profile.Email),                 // a locator, in a browser story
///
/// Step.Do(() => Settings.OpenAsync())
///     .Redact(Redaction.Selector("[data-secret]"))  // anything matching a CSS selector
///     .Redact(Redaction.Text("email")),             // any text that looks like an e-mail address
/// </code>
/// <para>
/// <b>Deterministic, never guessed.</b> Nothing reads the picture: what is covered is what the story
/// and <c>look.redact</c> name — an element, a selector, a pattern matched against the page's text,
/// an AutomationId or a fixed area on a desktop. A pattern that matches nothing covers nothing.
/// </para>
/// <para>
/// A step's redaction holds from that step to the end of the story, across new takes: data that
/// appeared on screen stays on screen, and a cover that came off with the next step would leak it.
/// </para>
/// </summary>
public sealed class Redaction
{
    private Redaction(RedactionKind kind, string? value = null, RedactArea? area = null, Func<object>? find = null)
    {
        Kind = kind;
        Value = value;
        Area = area;
        Find = find;
    }

    /// <summary>What this covers. See <see cref="RedactionKind"/>.</summary>
    public RedactionKind Kind { get; }

    /// <summary>The CSS selector, the text pattern or the AutomationId, by <see cref="Kind"/>.</summary>
    public string? Value { get; }

    /// <summary>The fixed area, for <see cref="RedactionKind.Area"/>.</summary>
    public RedactArea? Area { get; }

    /// <summary>
    /// Finds the element, for <see cref="RedactionKind.Element"/>: a <c>Func&lt;ILocator&gt;</c> in a
    /// browser, an <c>AutomationElement</c> on a desktop. Asked again and again while the story plays,
    /// so an element that is drawn anew is covered anew.
    /// </summary>
    public Func<object>? Find { get; }

    /// <summary>
    /// Every element matching a CSS selector, in a browser story. Covered in the same frame the page
    /// paints it, because the page itself watches for it.
    /// </summary>
    /// <param name="css">The selector, for example <c>"[data-secret]"</c> or <c>".account-number"</c>.</param>
    public static Redaction Selector(string css)
    {
        if (string.IsNullOrWhiteSpace(css))
            throw new ArgumentException("A redaction needs a selector to cover, such as \"[data-secret]\".", nameof(css));

        return new Redaction(RedactionKind.Selector, css.Trim());
    }

    /// <summary>
    /// Every piece of text on the page that matches a pattern, in a browser story — and every field
    /// whose value does. A name from <see cref="RedactLook.Presets"/> (<c>email</c>, <c>token</c>,
    /// <c>iban</c>, <c>card</c>) or a regular expression in the syntax JavaScript and .NET share.
    /// </summary>
    /// <param name="pattern">A preset's name, or a regular expression.</param>
    public static Redaction Text(string pattern)
    {
        if (string.IsNullOrWhiteSpace(pattern))
            throw new ArgumentException("A redaction needs a pattern, such as \"email\" or \"token\".", nameof(pattern));

        RedactLook.Check(pattern, "Redaction.Text");

        return new Redaction(RedactionKind.Text, pattern.Trim());
    }

    /// <summary>
    /// A fixed rectangle, in the picture's own pixels from its top-left corner: the page's viewport in
    /// a browser, the filmed window on a desktop. For what nothing can find — a canvas, a remote screen.
    /// </summary>
    public static Redaction Rectangle(int x, int y, int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);

        return new Redaction(RedactionKind.Area, area: new RedactArea(x, y, width, height));
    }

    /// <summary>
    /// The control with this AutomationId in the filmed window, on a desktop — wherever it moves.
    /// </summary>
    /// <param name="id">The control's AutomationId.</param>
    public static Redaction AutomationId(string id)
    {
        if (string.IsNullOrWhiteSpace(id))
            throw new ArgumentException("A redaction needs the control's AutomationId.", nameof(id));

        return new Redaction(RedactionKind.AutomationId, id.Trim());
    }

    /// <summary>
    /// An element an engine finds — what <c>.Redact(() =&gt; element)</c> makes. The browser's and the
    /// desktop's own <c>Redact</c> overloads call this; a story rarely needs to.
    /// </summary>
    /// <param name="find">Finds the element. Never called while the story is being read.</param>
    public static Redaction Element(Func<object> find)
        => new(RedactionKind.Element, find: find ?? throw new ArgumentNullException(nameof(find)));
}
