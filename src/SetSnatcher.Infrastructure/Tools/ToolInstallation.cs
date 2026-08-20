namespace SetSnatcher.Infrastructure.Tools;

public sealed record ToolInstallation(string Name, string? ExecutablePath, string? Version)
{
    public bool IsAvailable => !string.IsNullOrWhiteSpace(ExecutablePath) && File.Exists(ExecutablePath);
}
