namespace Cueline.Adapter.Window;

/// <summary>A window titled "cueline adapter", and nothing else.</summary>
internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();

        using var form = new Form { Text = "cueline adapter", Width = 480, Height = 320 };

        form.Controls.Add(new Label { Text = "a window", AutoSize = true, Left = 20, Top = 20 });

        Application.Run(form);
    }
}
