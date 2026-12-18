using Microsoft.Extensions.Configuration;

namespace FarolMl.Service.Services;

public static class SqlFiles
{
    public static string Read(IConfiguration config, string name)
    {
        var folder = config["Database:SqlPath"] ?? "database";
        var candidates = new[]
        {
            Path.Combine(AppContext.BaseDirectory, folder, name),
            Path.Combine(AppContext.BaseDirectory, name),
            Path.Combine(Directory.GetCurrentDirectory(), folder, name),
            Path.Combine(Directory.GetCurrentDirectory(), "..", "..", "..", folder, name),
        };
        var path = candidates.FirstOrDefault(File.Exists)
            ?? throw new FileNotFoundException(
                $"Arquivo SQL não encontrado: {name} (procurado em {string.Join(", ", candidates)})");
        return File.ReadAllText(path);
    }
}
