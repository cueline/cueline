namespace Cueline;

/// <summary>
/// Something is wrong with the story or the project, not with the browser or the page.
/// <para>
/// The distinction matters when a run fails: a Playwright exception means the application under
/// test did something unexpected, while this one means the recording was never going to work and
/// no amount of retrying will change that. Messages here are written to say why, because for most
/// people they will be the only documentation they ever read.
/// </para>
/// </summary>
/// <param name="message">What is wrong, and what to do about it.</param>
/// <param name="innerException">What caused it, or <c>null</c>.</param>
public class CuelineException(string message, Exception? innerException = null) : Exception(message, innerException);
