using InZoi.Generator;

if (args is not [var command, var configurationPath, ..] || command is not ("fetch" or "generate") || (command == "fetch" && args.Length != 3))
{
    Console.Error.WriteLine("Usage: InZoi.Generator fetch <configuration.json> <server address>");
    Console.Error.WriteLine("       InZoi.Generator generate <configuration.json>");
    return 1;
}

var configuration = Configuration.Read(configurationPath);
if (command == "fetch")
{
    using var server = new GameServer(new Uri(args[2]));
    await new DefinitionFetcher(server, configuration).FetchAsync();
}

new ApiWriter(configuration, Definitions.Read(configuration.Definitions)).Write();
return 0;
