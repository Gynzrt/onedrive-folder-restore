using OneDriveFolderRestore.Core.Text;

namespace OneDriveFolderRestore.App;

internal static class Program
{
    /// <summary>
    /// Optional arguments: --source PATH --dest PATH (pre-select folders), --lang vi|en.
    /// Without arguments the user clicks "Scan".
    /// </summary>
    [STAThread]
    private static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        string? source = null, destination = null;
        Language? language = null;
        for (var i = 0; i + 1 < args.Length; i += 2)
        {
            switch (args[i].ToLowerInvariant())
            {
                case "--source":
                    source = args[i + 1];
                    break;
                case "--dest":
                    destination = args[i + 1];
                    break;
                case "--lang":
                    language = LanguageDetection.Parse(args[i + 1]);
                    break;
            }
        }

        var pair = source is not null && destination is not null ? (source, destination) : ((string, string)?)null;
        Application.Run(new MainForm(pair, language));
    }
}
