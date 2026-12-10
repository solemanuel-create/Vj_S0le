using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Xunit;

namespace Vj_S0le_0.Tests;

/// <summary>
/// Source files must stay UTF-8 without a BOM and without mojibake.
///
/// Background: a tool that read the file as Windows-1252 and wrote it back as
/// UTF-8 turned every em dash into three garbage characters (bytes
/// C3 A2 E2 82 AC E2 80 9D) and prepended a BOM. The compiler happily
/// accepted it, so the corruption only surfaced as garbage in the diff.
/// These tests fail loudly instead.
///
/// The em dash check is deliberately narrow: it looks for the exact byte
/// sequence of the mojibake, not for "any non-ASCII character", because the
/// source is legitimately written in Portuguese with accents.
/// </summary>
public class SourceEncodingTests
{
    // The mojibake of an em dash: U+00E2 U+20AC U+201D. The trailing U+201D is
    // the giveaway - a correct em dash is U+2014 and never appears here.
    // Written as code points so this file does not itself contain the pattern
    // it is looking for.
    private static readonly byte[] MojibakeEmDash =
    {
        0xC3, 0xA2, 0xE2, 0x82, 0xAC, 0xE2, 0x80, 0x9D
    };

    private static readonly byte[] Utf8Bom = { 0xEF, 0xBB, 0xBF };

    /// <summary>
    /// Walks up from the test assembly to the repository root - the folder
    /// that holds Vj_S0le_0.slnx - so the test works from bin/Debug and
    /// bin/Release alike, and from CI.
    /// </summary>
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            if (Directory.GetFiles(dir.FullName, "Vj_S0le_0.slnx").Length > 0)
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException(
            "Vj_S0le_0.slnx not found above " + AppContext.BaseDirectory);
    }

    private static IEnumerable<string> SourceFiles()
    {
        var root = RepoRoot();
        var extensions = new[] { ".cs", ".xaml", ".csproj", ".cpp", ".h", ".md", ".ps1", ".bat", ".yml" };

        return Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
            .Where(p => extensions.Contains(Path.GetExtension(p), StringComparer.OrdinalIgnoreCase))
            // Build output and VCS metadata are not sources.
            .Where(p => !p.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar))
            .Where(p => !p.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar))
            .Where(p => !p.Contains(Path.DirectorySeparatorChar + ".git" + Path.DirectorySeparatorChar))
            .Where(p => !p.Contains(Path.DirectorySeparatorChar + "dist" + Path.DirectorySeparatorChar))
            .OrderBy(p => p, StringComparer.Ordinal);
    }

    [Fact]
    public void SourceFilesAreValidUtf8()
    {
        var broken = new List<string>();

        foreach (var path in SourceFiles())
        {
            var bytes = File.ReadAllBytes(path);
            // Throws on invalid sequences instead of silently substituting
            // replacement characters, which is what let the corruption through.
            try
            {
                var strict = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);
                strict.GetString(bytes);
            }
            catch (DecoderFallbackException)
            {
                broken.Add(Relative(path));
            }
        }

        Assert.True(broken.Count == 0,
            "these files are not valid UTF-8: " + string.Join(", ", broken));
    }

    [Fact]
    public void SourceFilesHaveNoUtf8Bom()
    {
        // Code and documentation: UTF-8 without BOM. The C# compiler, the XAML
        // markup compiler and every Markdown renderer default to UTF-8 when
        // there is no BOM, and a BOM shows up as a stray U+FEFF in the first
        // line of a file.
        //
        // PowerShell and batch are the exception - see
        // PowerShellScriptsWithNonAsciiHaveBom below.
        var withBom = SourceFiles()
            .Where(p => !IsScript(p))
            .Where(p =>
            {
                var bytes = File.ReadAllBytes(p);
                return bytes.Length >= 3
                    && bytes[0] == Utf8Bom[0]
                    && bytes[1] == Utf8Bom[1]
                    && bytes[2] == Utf8Bom[2];
            })
            .Select(Relative)
            .ToList();

        Assert.True(withBom.Count == 0,
            "these files start with a UTF-8 BOM (strip it before committing): "
            + string.Join(", ", withBom));
    }

    [Fact]
    public void PowerShellScriptsWithNonAsciiHaveBom()
    {
        // Windows PowerShell 5.1 reads a script without a BOM as the system
        // ANSI code page (1252 here), so every accented character in the file
        // is decoded as mojibake before the script even runs. That is not
        // cosmetic: package-portable.ps1 wrote its "LEIA-ME.txt" with the
        // mangled text, and the broken file shipped in dist/.
        //
        // Fix: keep such scripts ASCII-only, or give them a BOM. The BOM is
        // the option that preserves the accented comments.
        var broken = new List<string>();

        foreach (var path in SourceFiles().Where(IsScript))
        {
            var bytes = File.ReadAllBytes(path);
            var hasBom = bytes.Length >= 3
                && bytes[0] == Utf8Bom[0]
                && bytes[1] == Utf8Bom[1]
                && bytes[2] == Utf8Bom[2];

            var text = new UTF8Encoding(false).GetString(bytes);
            var hasNonAscii = text.Any(c => c > 127 && c != '\uFEFF');

            if (hasNonAscii && !hasBom)
            {
                broken.Add(Relative(path));
            }
        }

        Assert.True(broken.Count == 0,
            "these scripts have non-ASCII characters but no BOM, so PowerShell 5.1 "
            + "decodes them as ANSI and mangles the text: " + string.Join(", ", broken));
    }

    [Fact]
    public void SourceFilesHaveNoMojibake()
    {
        var corrupted = new List<string>();

        foreach (var path in SourceFiles())
        {
            if (Contains(File.ReadAllBytes(path), MojibakeEmDash))
            {
                corrupted.Add(Relative(path));
            }
        }

        Assert.True(corrupted.Count == 0,
            "these files contain mojibake (em dash written as Windows-1252) - "
            + "the file was saved with the wrong encoding: " + string.Join(", ", corrupted));
    }

    private static bool IsScript(string path)
    {
        var ext = Path.GetExtension(path);
        return ext.Equals(".ps1", StringComparison.OrdinalIgnoreCase)
            || ext.Equals(".bat", StringComparison.OrdinalIgnoreCase)
            || ext.Equals(".cmd", StringComparison.OrdinalIgnoreCase);
    }

    private static bool Contains(byte[] haystack, byte[] needle)
    {
        for (var i = 0; i <= haystack.Length - needle.Length; i++)
        {
            var match = true;
            for (var j = 0; j < needle.Length; j++)
            {
                if (haystack[i + j] != needle[j])
                {
                    match = false;
                    break;
                }
            }

            if (match)
            {
                return true;
            }
        }

        return false;
    }

    private static string Relative(string path)
    {
        var root = RepoRoot();
        return path.StartsWith(root, StringComparison.OrdinalIgnoreCase)
            ? path.Substring(root.Length).TrimStart(Path.DirectorySeparatorChar, '/')
            : path;
    }
}
