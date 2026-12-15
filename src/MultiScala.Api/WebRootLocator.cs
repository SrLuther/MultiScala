namespace MultiScala.Api;

public static class WebRootLocator
{
    public static string Resolve(string applicationBaseDirectory)
    {
        var baseDirectory = Path.GetFullPath(applicationBaseDirectory);
        var outputWebRoot = Path.Combine(baseDirectory, "wwwroot");
        if (Directory.Exists(outputWebRoot)) return outputWebRoot;

        // In source builds the app binaries live under src/MultiScala.Api/bin/<Configuration>/<TFM>.
        // Find the project assets independent of the process current working directory.
        for (var directory = new DirectoryInfo(baseDirectory); directory is not null; directory = directory.Parent)
        {
            var projectWebRoot = Path.Combine(directory.FullName, "src", "MultiScala.Api", "wwwroot");
            if (Directory.Exists(projectWebRoot)) return projectWebRoot;

            if (directory.Name.Equals("MultiScala.Api", StringComparison.OrdinalIgnoreCase))
            {
                projectWebRoot = Path.Combine(directory.FullName, "wwwroot");
                if (Directory.Exists(projectWebRoot)) return projectWebRoot;
            }
        }

        // Keep the expected publish location. The hosting layer can report missing assets clearly.
        return outputWebRoot;
    }
}
