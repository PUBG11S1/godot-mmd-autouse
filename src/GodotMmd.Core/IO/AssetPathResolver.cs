namespace GodotMmd.Core.IO;

public static class AssetPathResolver
{
    public static string ResolveWithinRoot(string rootDirectory, string relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath))
            throw new MmdFormatException("Asset path is empty.");
        if (Path.IsPathRooted(relativePath))
            throw new MmdFormatException($"Rooted asset path is not allowed: {relativePath}");

        var root = Path.GetFullPath(rootDirectory).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            + Path.DirectorySeparatorChar;
        var normalizedRelative = relativePath.Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar);
        var resolved = Path.GetFullPath(Path.Combine(root, normalizedRelative));
        if (!resolved.StartsWith(root, StringComparison.OrdinalIgnoreCase))
            throw new MmdFormatException($"Asset path escapes the PMX directory: {relativePath}");
        return resolved;
    }
}
