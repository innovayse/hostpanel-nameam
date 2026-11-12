using System.Text;
using System.Text.Json;
using System.Xml.Linq;

namespace Innovayse.Hostpanel.Plugins.NameAm.Tests.Support;

/// <summary>
/// The one place the tests read the files of the repository: where its root is, any file below it as text, lines, bytes
/// or XML, the manifest as written there, and the size in the header of a WebP image.
/// </summary>
public static class PluginFiles
{
    /// <summary>The name of the manifest at the repository root.</summary>
    private const string ManifestFile = "plugin.json";

    /// <summary>The smallest file that can hold a WebP header with a size.</summary>
    private const int MinWebpBytes = 30;

    /// <summary>
    /// Finds the repository root: the nearest folder above the test output that holds a solution file.
    /// </summary>
    /// <returns>The repository root folder.</returns>
    public static string RepositoryRoot()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && folder.GetFiles("*.sln").Length == 0)
        {
            folder = folder.Parent;
        }

        return folder?.FullName
            ?? throw new InvalidOperationException("The repository root was not found above the test output.");
    }

    /// <summary>Builds the path of a file of the repository.</summary>
    /// <param name="parts">The folders and the file name below the repository root.</param>
    /// <returns>The absolute path.</returns>
    public static string FilePath(params string[] parts)
    {
        return Path.Combine([RepositoryRoot(), .. parts]);
    }

    /// <summary>Tells whether a file of the repository exists.</summary>
    /// <param name="parts">The folders and the file name below the repository root.</param>
    /// <returns><see langword="true"/> when the file exists.</returns>
    public static bool Exists(params string[] parts)
    {
        return File.Exists(FilePath(parts));
    }

    /// <summary>Reads a file of the repository as text.</summary>
    /// <param name="parts">The folders and the file name below the repository root.</param>
    /// <returns>The text of the file.</returns>
    public static string ReadText(params string[] parts)
    {
        return File.ReadAllText(FilePath(parts));
    }

    /// <summary>Reads a file of the repository as lines.</summary>
    /// <param name="parts">The folders and the file name below the repository root.</param>
    /// <returns>The lines of the file.</returns>
    public static string[] ReadLines(params string[] parts)
    {
        return File.ReadAllLines(FilePath(parts));
    }

    /// <summary>Reads a file of the repository as bytes.</summary>
    /// <param name="parts">The folders and the file name below the repository root.</param>
    /// <returns>The content of the file.</returns>
    public static byte[] ReadBytes(params string[] parts)
    {
        return File.ReadAllBytes(FilePath(parts));
    }

    /// <summary>Lists the files of a folder of the repository.</summary>
    /// <param name="folder">The folder below the repository root.</param>
    /// <param name="pattern">The file name pattern.</param>
    /// <returns>The absolute paths of the files that match.</returns>
    public static string[] Files(string folder, string pattern)
    {
        return Directory.GetFiles(FilePath(folder), pattern);
    }

    /// <summary>
    /// Loads an XML file of the repository. A document type definition is refused, so nothing external is read.
    /// </summary>
    /// <param name="parts">The folders and the file name below the repository root.</param>
    /// <returns>The document.</returns>
    public static XDocument LoadXml(params string[] parts)
    {
        return XDocument.Load(FilePath(parts));
    }

    /// <summary>Reads the manifest as written in the repository.</summary>
    /// <returns>The text of <c>plugin.json</c>.</returns>
    public static string ReadManifestText()
    {
        return ReadText(ManifestFile);
    }

    /// <summary>Parses the manifest as written in the repository.</summary>
    /// <returns>The parsed manifest; the caller disposes it.</returns>
    public static JsonDocument ReadManifestDocument()
    {
        return JsonDocument.Parse(ReadManifestText());
    }

    /// <summary>Reads the pixel size of a WebP image from its header.</summary>
    /// <param name="bytes">The file content.</param>
    /// <returns>
    /// The width and height, or <see langword="null"/> when the content is not a lossy, lossless or extended WebP
    /// image.
    /// </returns>
    public static (int Width, int Height)? ReadWebpSize(byte[] bytes)
    {
        if (bytes.Length < MinWebpBytes
            || Encoding.ASCII.GetString(bytes, 0, 4) != "RIFF"
            || Encoding.ASCII.GetString(bytes, 8, 4) != "WEBP")
        {
            return null;
        }

        var chunk = Encoding.ASCII.GetString(bytes, 12, 4);
        if (chunk == "VP8 ")
        {
            return (BitConverter.ToUInt16(bytes, 26) & 0x3FFF, BitConverter.ToUInt16(bytes, 28) & 0x3FFF);
        }

        if (chunk == "VP8L")
        {
            var bits = BitConverter.ToUInt32(bytes, 21);
            return ((int)(bits & 0x3FFF) + 1, (int)((bits >> 14) & 0x3FFF) + 1);
        }

        if (chunk == "VP8X")
        {
            var width = (bytes[24] | (bytes[25] << 8) | (bytes[26] << 16)) + 1;
            var height = (bytes[27] | (bytes[28] << 8) | (bytes[29] << 16)) + 1;
            return (width, height);
        }

        return null;
    }
}
