namespace IconsMappingGenerator;

public record GenerateOptions(string FilePath, string Namespace = "ClassIsland.Core.Icons")
{
    public string FilePath { get; } = FilePath;
    public string Namespace { get; } = string.IsNullOrWhiteSpace(Namespace) ? "ClassIsland.Core.Icons" : Namespace;
}