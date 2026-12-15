namespace ClaimBridge.IntegrationTests;

internal static class TestEnvHelper
{
    public static string GetDefaultConnectionString()
    {
        var fromEnv = Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection");
        if (!string.IsNullOrWhiteSpace(fromEnv))
        {
            return fromEnv;
        }

        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var envFile = Path.Combine(dir.FullName, ".env");
            if (File.Exists(envFile))
            {
                foreach (var rawLine in File.ReadAllLines(envFile))
                {
                    var line = rawLine.Trim();
                    if (line.StartsWith("ConnectionStrings__DefaultConnection=", StringComparison.Ordinal))
                    {
                        var value = line["ConnectionStrings__DefaultConnection=".Length..].Trim();
                        return value.Trim('"');
                    }
                }
            }
            dir = dir.Parent;
        }

        throw new InvalidOperationException(
            "ConnectionStrings__DefaultConnection not found in environment or .env file.");
    }
}
