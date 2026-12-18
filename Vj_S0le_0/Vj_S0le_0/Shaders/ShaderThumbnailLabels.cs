namespace Vj_S0le_0.Shaders;

public static class ShaderThumbnailLabels
{
    public static string Title(string file)
    {
        var name = System.IO.Path.GetFileNameWithoutExtension(file.Replace('\\', '/'));
        name = name.Replace('-', ' ').Replace('_', ' ').Trim();
        return name.Length == 0 ? file : char.ToUpperInvariant(name[0]) + name[1..];
    }
}
