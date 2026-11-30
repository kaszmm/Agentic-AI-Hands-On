/// <summary>Shared by every demo (linked into each .csproj). Loads KEY=value lines from the nearest .env file (searching parent folders) into environment variables.
/// Variables that are already set win, so `export OPENAI_API_KEY=...` still overrides the file.</summary>
public static class Env
{
    public static void Load()
    {
        var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, ".env"))) dir = dir.Parent;
        if (dir is null) return;

        foreach (var line in File.ReadAllLines(Path.Combine(dir.FullName, ".env")))
        {
            if (line.TrimStart().StartsWith('#') || line.Split('=', 2) is not [var key, var value]) continue;
            if (Environment.GetEnvironmentVariable(key.Trim()) is null)
                Environment.SetEnvironmentVariable(key.Trim(), value.Trim());
        }
    }
}
