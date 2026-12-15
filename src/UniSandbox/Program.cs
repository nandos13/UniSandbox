using System.CommandLine;

RootCommand rootCommand = new(
    "Checks that Unity packages compile in every Unity editor version they support.");

return rootCommand.Parse(args).Invoke();
