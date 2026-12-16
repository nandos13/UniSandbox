using System.CommandLine;
using UniSandbox;

Option<FileInfo> configOption = CommandHelpers.CreateConfigOption();
RootCommand rootCommand = new(
    "Checks that Unity packages compile in every Unity editor version they support.");
rootCommand.Options.Add(configOption);
rootCommand.Subcommands.Add(ListCommand.Create(configOption));
rootCommand.Subcommands.Add(CreateCommand.Create(configOption));
rootCommand.Subcommands.Add(OpenCommand.Create(configOption));
rootCommand.Subcommands.Add(CheckCommand.Create(configOption));

return rootCommand.Parse(args).Invoke();
