using DotNetEnv;

namespace Huddle.Infrastructure.Configuration;

public static class LocalEnvironment
{
    public static string? Load()
    {
        var repositoryRoot = RepositoryRoot.Find();
        if (repositoryRoot is null)
        {
            return null;
        }

        var envPath = Path.Combine(repositoryRoot, ".env");
        if (File.Exists(envPath))
        {
            Env.NoClobber().Load(envPath);
        }

        return repositoryRoot;
    }
}
