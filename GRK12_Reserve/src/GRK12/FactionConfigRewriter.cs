using System;
using System.Collections.Generic;

namespace GRK12_Reserve
{
    /// <summary>
    /// Copies the complete vanilla RealWare row and changes only the faction ID
    /// and enabled flag. Unknown columns are intentionally preserved.
    /// </summary>
    internal static class FactionConfigRewriter
    {
        private const string FactionMarker = "#factions";
        private const string EndMarker = "#end";

        internal static string Rewrite(string source)
        {
            if (source == null)
                throw new ArgumentNullException("source");

            string newline = source.IndexOf("\r\n", StringComparison.Ordinal) >= 0
                ? "\r\n"
                : "\n";
            string[] sourceLines = source.Split(
                new[] { "\r\n", "\n", "\r" },
                StringSplitOptions.None);
            var lines = new List<string>(sourceLines);

            int markerIndex = FindMarker(lines, FactionMarker, 0);
            if (markerIndex < 0)
                throw new InvalidOperationException("The resource has no #factions table.");

            int headerIndex = markerIndex + 1;
            while (headerIndex < lines.Count && string.IsNullOrWhiteSpace(lines[headerIndex]))
                headerIndex++;

            if (headerIndex >= lines.Count)
                throw new InvalidOperationException("The #factions table has no header.");

            string[] headers = lines[headerIndex].Split('\t');
            int idColumn = FindColumn(headers, "Id");
            int enabledColumn = FindColumn(headers, "Enabled");

            if (idColumn < 0)
                throw new InvalidOperationException("The #factions table has no Id column.");

            int endIndex = FindMarker(lines, EndMarker, headerIndex + 1);
            int tableLimit = endIndex >= 0 ? endIndex : lines.Count;
            string[] donorRow = null;

            for (int i = headerIndex + 1; i < tableLimit; i++)
            {
                string line = lines[i];
                if (string.IsNullOrWhiteSpace(line) || line.TrimStart().StartsWith("#", StringComparison.Ordinal))
                    continue;

                string[] cells = line.Split('\t');
                if (idColumn >= cells.Length)
                    continue;

                string id = cells[idColumn].Trim();
                if (string.Equals(id, FactionRegistrar.FactionId, StringComparison.Ordinal))
                    return source;

                if (string.Equals(id, "RealWare", StringComparison.Ordinal))
                {
                    donorRow = new string[headers.Length];
                    for (int cell = 0; cell < donorRow.Length; cell++)
                        donorRow[cell] = cell < cells.Length ? cells[cell] : string.Empty;
                }
            }

            if (donorRow == null)
                throw new InvalidOperationException(
                    "Could not find the vanilla RealWare row to clone; leaving faction config unchanged.");

            donorRow[idColumn] = FactionRegistrar.FactionId;
            if (enabledColumn >= 0)
                donorRow[enabledColumn] = "TRUE";

            string newRow = string.Join("\t", donorRow);
            if (endIndex >= 0)
                lines.Insert(endIndex, newRow);
            else
                lines.Add(newRow);

            return string.Join(newline, lines.ToArray());
        }

        private static int FindMarker(IList<string> lines, string marker, int startIndex)
        {
            for (int i = startIndex; i < lines.Count; i++)
            {
                string value = lines[i].Trim('\uFEFF', ' ', '\t');
                if (string.Equals(value, marker, StringComparison.OrdinalIgnoreCase))
                    return i;
            }
            return -1;
        }

        private static int FindColumn(string[] headers, string name)
        {
            for (int i = 0; i < headers.Length; i++)
            {
                if (string.Equals(headers[i].Trim(), name, StringComparison.OrdinalIgnoreCase))
                    return i;
            }
            return -1;
        }
    }
}
