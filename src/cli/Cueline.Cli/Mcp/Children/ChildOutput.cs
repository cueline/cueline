using System.Text;

namespace Cueline.Cli.Mcp;

/// <summary>
/// What a child process prints, taken from both its streams' threads: the first lines and the last
/// ones, with a count of those left out between them, and its standard output whole. Each line is
/// also passed on as it arrives, until the run is over.
/// </summary>
/// <param name="headLines">Lines kept from the start: what was run, and on what.</param>
/// <param name="tailLines">Lines kept from the end: how it ended, which is what an agent acts on.</param>
/// <param name="line">Called with each line, from either stream's thread; may be <c>null</c>.</param>
internal sealed class ChildOutput(int headLines, int tailLines, Action<string>? line)
{
    private readonly List<string> _head = [];
    private readonly Queue<string> _tail = new();
    private readonly StringBuilder _standard = new();
    private readonly Lock _gate = new();
    private int _dropped;
    private bool _running = true;

    /// <summary>Takes one line, from standard output or from standard error.</summary>
    public void Take(string text, bool fromStandard)
    {
        lock (_gate)
        {
            if (fromStandard)
                _standard.Append(text).Append('\n');

            if (_head.Count < headLines)
            {
                _head.Add(text);
            }
            else
            {
                _tail.Enqueue(text);

                if (_tail.Count > tailLines)
                {
                    _tail.Dequeue();
                    _dropped++;
                }
            }

            if (!_running)
                return;
        }

        line?.Invoke(text);
    }

    /// <summary>Passes no more lines on: the run is over, or abandoned.</summary>
    public void Stop()
    {
        lock (_gate)
            _running = false;
    }

    /// <summary>Stops passing lines on, and hands back what was kept: the lines said, and standard output whole.</summary>
    public (string Said, string Json) Finish()
    {
        lock (_gate)
        {
            _running = false;

            var kept = _dropped == 0
                ? _head.Concat(_tail)
                : _head.Append($"… {_dropped} line(s) left out …").Concat(_tail);

            return (string.Join('\n', kept) + "\n", _standard.ToString());
        }
    }
}
