using System.Drawing;
using System.IO;

namespace MoonBox.WPF.Resources;

/// <summary>
/// Image assets shipped as raw embedded files rather than resx entries.
/// A resx <see cref="System.Drawing.Bitmap"/> is stored in a preserialized format that requires
/// System.Resources.Extensions when read, and LaunchBox loads its own copy of that assembly.
/// </summary>
internal static class AppResources
{
    private const string Icon32ResourceName = "MoonBox.WPF.Resources.icon-32px.png";

    private static readonly Lazy<Image> LazyIcon32 = new(() => LoadImage(Icon32ResourceName));

    internal static Image Icon32 => LazyIcon32.Value;

    private static Image LoadImage(string resourceName)
    {
        using Stream resource = typeof(AppResources).Assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Embedded resource '{resourceName}' was not found.");

        var buffer = new MemoryStream();
        resource.CopyTo(buffer);
        buffer.Position = 0;

        // GDI+ keeps reading from the stream for the bitmap's lifetime, so the buffer is intentionally not disposed.
        return new Bitmap(buffer);
    }
}
