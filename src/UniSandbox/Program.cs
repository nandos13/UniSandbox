using System.CommandLine;
using UniSandbox;

RootCommand rootCommand = new(
    "Checks that Unity packages compile in every Unity editor version they support.");
rootCommand.Subcommands.Add(ListCommand.Create());

return rootCommand.Parse(args).Invoke();
