using System.Text;
using OneDriveFolderRestore.Cli;
using OneDriveFolderRestore.Core;
using OneDriveFolderRestore.Core.Execution;

Console.OutputEncoding = Encoding.UTF8;
Console.InputEncoding = Encoding.UTF8;
var app = new CliApp(RestoreService.CreateDefault(), Console.Out, Console.In, JsonLinesJournal.CreateInDefaultDirectory);
return app.Run(args);
