using Microsoft.Playwright;

namespace Cueline.Playwright;

/// <summary>
/// Covering an element a browser story finds with a locator — see <see cref="Redaction"/>.
/// <code>
/// Step.Do(() => Profile.OpenAsync())
///     .Cue("en", "Your profile shows the address we write to.")
///     .Redact(() => Profile.Email),
/// </code>
/// </summary>
public static class PlaywrightRedactions
{
    extension(Step step)
    {
        /// <summary>
        /// Covers every element this locator finds, from this step to the end of the story — in the
        /// film, the guide's pictures and every inset.
        /// <para>
        /// Handed over as a function, like everything that touches the page in a story: the story is
        /// read once without a browser. Asked again at the start of every step, before every picture
        /// and every 40 milliseconds in between, so an element drawn anew
        /// is covered anew. For data that must not show even for one frame, name it with
        /// <see cref="Redaction.Selector"/> or <see cref="Redaction.Text"/>, which the page covers in
        /// the frame it paints it.
        /// </para>
        /// </summary>
        /// <param name="element">Finds the element, when the story plays.</param>
        public Step Redact(Func<ILocator> element)
        {
            ArgumentNullException.ThrowIfNull(element);

            return step.Redact(Redaction.Element(() => element()));
        }
    }
}
