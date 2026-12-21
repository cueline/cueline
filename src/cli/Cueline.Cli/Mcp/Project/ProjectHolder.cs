using ModelContextProtocol;

namespace Cueline.Cli.Mcp;

/// <summary>
/// The project a <c>cueline mcp</c> server works on — which, for a server started with
/// <c>--beginner</c> in a folder that has no <c>cueline.json</c> yet, appears only once
/// <c>create_project</c> has made one.
/// <para>
/// Why a holder and not the project itself: a person who has never programmed starts the server
/// where they are and asks for a film. The server cannot refuse to start there, and the tools that
/// read a project have to find it once it exists, without the client restarting the server.
/// </para>
/// </summary>
internal sealed class ProjectHolder
{
    private McpProject? _current;

    /// <param name="folder">Where the server was started: where a new project is made.</param>
    /// <param name="current">The project found there, or <c>null</c> for none yet.</param>
    public ProjectHolder(string folder, McpProject? current)
    {
        Folder = Path.GetFullPath(folder);
        _current = current;
    }

    /// <summary>Where the server was started.</summary>
    public string Folder { get; }

    /// <summary>The project, or <c>null</c> while there is none.</summary>
    public McpProject? Current => _current;

    /// <summary>The project.</summary>
    /// <exception cref="McpException">There is no project yet: the message says to make one.</exception>
    public McpProject Project => _current ?? throw new McpException(
        $"There is no Cueline project in '{Folder}' yet. Make one first with create_project " +
        "(ask the person what the film should show; every other setting has a default).");

    /// <summary>
    /// The project a beginner's server serves from <paramref name="folder"/>: the one it is in, or else
    /// the one project in a folder directly below it — where <c>create_project</c> made it, so the next
    /// conversation, started in the same place, finds it again.
    /// </summary>
    public static ProjectHolder ForBeginner(string folder)
    {
        var start = Path.GetFullPath(folder);

        if (ProjectRoot.Find(start) is { } root)
            return new ProjectHolder(folder, McpProject.Open(root, assembly: null));

        var below = Directory.Exists(start)
            ? Directory.EnumerateDirectories(start)
                .Where(d => File.Exists(Path.Combine(d, ProjectRoot.MarkerFileName)))
                .Take(2)
                .ToList()
            : [];

        return new ProjectHolder(folder, below.Count == 1 ? McpProject.Open(below[0], assembly: null) : null);
    }

    /// <summary>Takes up the project just made in <paramref name="root"/>.</summary>
    public McpProject Open(string root)
    {
        _current = McpProject.Open(root, assembly: null);

        return _current;
    }

    /// <summary>Reads the project again after its <c>cueline.json</c> was changed.</summary>
    public McpProject Reload() => Open(Project.Root);
}
