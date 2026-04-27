using System.Text;

namespace DAPLinkLibrary;

public static class OpenOcdHelper
{
    public static string ParseMdwIdResponse(string output)
    {
        foreach (var line in output.Split('\n'))
        {
            var trimmed = line.Trim();

            // пропускаем prompt и пустые строки
            if (string.IsNullOrWhiteSpace(trimmed))
                continue;

            if (trimmed.StartsWith(">"))
                continue;

            // ищем строки формата:
            // 0x........: xx xx xx
            var colonIndex = trimmed.IndexOf(':');
            if (colonIndex < 0)
                continue;

            var dataPart = trimmed[(colonIndex + 1)..].Trim();
            var parts = dataPart.Split(' ', StringSplitOptions.RemoveEmptyEntries);

            if (parts.Length == 0)
                continue;

            var sb = new StringBuilder();

            foreach (var p in parts)
            {
                if (p.Length == 8) // 32-bit word
                    sb.Append(p);
            }

            return sb.ToString();
        }

        return string.Empty;
    }
}

