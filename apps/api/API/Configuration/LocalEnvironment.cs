using DotNetEnv;

namespace API.Configuration;

public static class LocalEnvironment
{
    public static void Load()
    {
        if (TryLoadFrom(Directory.GetCurrentDirectory()))
        {
            return;
        }

        TryLoadFrom(AppContext.BaseDirectory);
    }

    private static bool TryLoadFrom(string start)
    {
        var directory = new DirectoryInfo(start);
        while (directory is not null)
        {
            var envPath = Path.Combine(directory.FullName, ".env");
            if (File.Exists(envPath))
            {
                Env.NoClobber().Load(envPath);
                return true;
            }

            directory = directory.Parent;
        }

        return false;
    }
}
