using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace MasterOfDifficulty.Core.Tests.Localization;

// The language files, read as strictly as the game wants them. Tests only.
internal static class CsvFile
{
    private static readonly Lazy<string> FolderPath = new(() =>
    {
        var dir = AppContext.BaseDirectory;
        while (dir != null && !File.Exists(Path.Combine(dir, "MasterOfDifficulty.sln")))
        {
            dir = Path.GetDirectoryName(dir);
        }
        return Path.Combine(dir ?? throw new InvalidOperationException("The repo root was not found."),
            "src", "MasterOfDifficulty", "Localizations");
    });

    public static string Folder => FolderPath.Value;

    // The lines after the header, without their line ends. The last line may end with one.
    public static string[] Lines(string path)
    {
        var text = new UTF8Encoding(false, true).GetString(File.ReadAllBytes(path));
        if (text.EndsWith('\n'))
        {
            text = text.Substring(0, text.Length - 1);
        }
        return text.Split('\n').Select(line => line.EndsWith('\r') ? line.Substring(0, line.Length - 1) : line).ToArray();
    }

    public static List<(string Id, string Text, string Comment)> Read(string path)
    {
        var rows = new List<(string, string, string)>();
        foreach (var line in Lines(path).Skip(1))
        {
            var cells = Cells(line);
            if (cells.Count != 3)
            {
                throw new FormatException($"Not three cells: {line}");
            }
            rows.Add((cells[0], cells[1], cells[2]));
        }
        return rows;
    }

    private static List<string> Cells(string line)
    {
        var cells = new List<string>();
        var i = 0;
        while (true)
        {
            var cell = new StringBuilder();
            if (i < line.Length && line[i] == '"')
            {
                i++;
                while (true)
                {
                    if (i >= line.Length)
                    {
                        throw new FormatException($"Unclosed quote: {line}");
                    }
                    if (line[i] != '"')
                    {
                        cell.Append(line[i++]);
                    }
                    else if (i + 1 < line.Length && line[i + 1] == '"')
                    {
                        cell.Append('"');
                        i += 2;
                    }
                    else
                    {
                        i++;
                        break;
                    }
                }
                if (i < line.Length && line[i] != ',')
                {
                    throw new FormatException($"Text after a closing quote: {line}");
                }
            }
            else
            {
                while (i < line.Length && line[i] != ',')
                {
                    if (line[i] == '"')
                    {
                        throw new FormatException($"A quote in an unquoted cell: {line}");
                    }
                    cell.Append(line[i++]);
                }
            }
            cells.Add(cell.ToString());
            if (i >= line.Length)
            {
                return cells;
            }
            i++;
        }
    }
}
