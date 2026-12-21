using OpenQA.Selenium;

namespace Cueline.Selenium;

/// <summary>
/// Covering an element a Selenium story finds with a <see cref="By"/> — see <see cref="Redaction"/>.
/// <code>
/// Step.Do(() => Profile.OpenAsync())
///     .Cue("en", "Your profile shows the address we write to.")
///     .Redact(() => Profile.Email),
/// </code>
/// </summary>
public static class SeleniumRedactions
{
    extension(Step step)
    {
        /// <summary>
        /// Covers every element this <see cref="By"/> finds, from this step to the end of the story — in
        /// the film, the guide's pictures and every inset.
        /// <para>
        /// Handed over as a function, like everything that touches the page in a story: the story is read
        /// once without a browser. Looked for again at the start of every step, before every picture and
        /// every few dozen milliseconds in between, so an element drawn anew is covered anew. For data that
        /// must not show even for one frame, name it with <see cref="Redaction.Selector"/> or
        /// <see cref="Redaction.Text"/>, which the page covers in the frame it paints it.
        /// </para>
        /// </summary>
        /// <param name="element">What finds the element, asked when the story plays.</param>
        public Step Redact(Func<By> element)
        {
            ArgumentNullException.ThrowIfNull(element);

            return step.Redact(Redaction.Element(() => element()));
        }

        /// <summary>
        /// Covers this element, from this step to the end of the story. It belongs to the page it was found
        /// on; for one the application draws anew, hand over the <see cref="By"/> that finds it instead.
        /// </summary>
        /// <param name="element">The element, found when the story plays.</param>
        public Step Redact(Func<IWebElement> element)
        {
            ArgumentNullException.ThrowIfNull(element);

            return step.Redact(Redaction.Element(() => element()));
        }
    }
}
