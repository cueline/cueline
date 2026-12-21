namespace Cueline;

/// <summary>
/// Where in its sentence a step's action falls, once a render has measured both.
/// <para>
/// Two kinds of step are narrated in opposite ways. An instruction — "click Add above the list" —
/// is said first and done as the sentence ends, the way a person explaining it would. A showing —
/// a board turning to its next scene, a reveal, a second version of the mail sliding in — is done
/// first and then talked about: a sentence about something that is not on screen yet is heard
/// before it can be followed.
/// </para>
/// </summary>
public enum ActionTiming
{
    /// <summary>
    /// Each step by what it does. A step that moves the pointer — a click, typing, filling a field
    /// through the camera — moves it with its sentence and acts as the sentence ends. Every other
    /// step acts as its sentence starts. The default: no story has to say which kind a step is.
    /// </summary>
    Auto,

    /// <summary>Every step acts as its sentence starts.</summary>
    ShowFirst,

    /// <summary>Every step waits so that its action ends with its sentence, pointer or not.</summary>
    ActLast,
}
