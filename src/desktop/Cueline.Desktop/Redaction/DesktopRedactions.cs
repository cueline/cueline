using System.Windows.Automation;

namespace Cueline.Desktop;

/// <summary>
/// Covering a control a desktop story finds — see <see cref="Redaction"/>.
/// <code>
/// Step.Do(() => Account.OpenAsync())
///     .Redact(() => Account.Window.ById("Iban")),
///
/// Step.Do(() => Account.OpenAsync())
///     .Redact(Redaction.AutomationId("Iban")),          // by id, wherever it moves
/// </code>
/// </summary>
public static class DesktopRedactions
{
    extension(Step step)
    {
        /// <summary>
        /// Covers this control, from this step to the end of the story. Found again every
        /// 50 milliseconds, so the block follows it.
        /// </summary>
        /// <param name="element">Finds the control, when the story plays.</param>
        public Step Redact(Func<AutomationElement> element)
        {
            ArgumentNullException.ThrowIfNull(element);

            return step.Redact(Redaction.Element(() => element()));
        }
    }
}
