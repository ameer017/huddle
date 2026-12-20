namespace Huddle.Infrastructure.Configuration;

public static class RepositoryRoot
{
    public static string? Find(params string?[] startPaths)
    {
        foreach (var startPath in startPaths)
        {
            if (string.IsNullOrWhiteSpace(startPath))
            {
                continue;
            }

            var found = WalkUp(startPath);
            if (found is not null)
            {
                return found;
            }
        }

        return WalkUp(Directory.GetCurrentDirectory())
            ?? WalkUp(AppContext.BaseDirectory);
    }

    private static string? WalkUp(string startPath)
    {
        DirectoryInfo? directory;
        try
        {
            directory = new DirectoryInfo(Path.GetFullPath(startPath));
        }
        catch (Exception)
        {
            return null;
        }

        if (!directory.Exists && directory.Parent is not null)
        {
            directory = directory.Parent;
        }

        while (directory is not null)
        {
            var globalJson = Path.Combine(directory.FullName, "global.json");
            var composeFile = Path.Combine(directory.FullName, "docker-compose.yml");
            if (File.Exists(globalJson) && File.Exists(composeFile))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        return null;
    }
}
