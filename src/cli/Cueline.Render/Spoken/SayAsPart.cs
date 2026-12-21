namespace Cueline.Render.Spoken;

/// <summary>
/// Text with a meaning the engine should know about: a date, a number, a version — from
/// <c>[[date:12.11.2026]]</c>, <c>[[number:1200]]</c>, <c>[[spell:PDF]]</c>.
/// </summary>
/// <param name="Kind">What it is, as the bracket named it: <c>date</c>, <c>time</c>, <c>number</c>, <c>ordinal</c>, <c>digits</c>, <c>telephone</c>, <c>spell</c>, <c>version</c>.</param>
/// <param name="Format">A date's or a time's order (<c>dmy</c>, <c>hms24</c>), or <c>null</c>.</param>
/// <param name="Text">The text itself.</param>
internal sealed record SayAsPart(string Kind, string? Format, string Text) : UtterancePart;
