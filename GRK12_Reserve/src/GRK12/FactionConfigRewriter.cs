using System;
using System.Collections.Generic;

namespace GRK12_Reserve
{
    /// <summary>
    /// Adds the GRK-12 row to the game's faction config before ConfigLoader parses it.
    /// Registering a FactionRecord after configs have loaded is not sufficient on builds
    /// where the runtime faction model is created from the parsed config during bootstrap.
    /// </summary>
    internal static class FactionConfigRewriter
    {
        private const string FactionMarker = "#factions";
        private const string EndMarker = "#end";

        private static readonly KeyValuePair<string, string>[] Values =
        {
            new KeyValuePair<string, string>("Id", FactionRegistrar.FactionId),
            new KeyValuePair<string, string>("Enabled", "TRUE"),
            new KeyValuePair<string, string>("InitialPower", "900"),
            new KeyValuePair<string, string>("InitialTechLevel", "1"),
            new KeyValuePair<string, string>("InitialPlayerReputation", "-10"),
            new KeyValuePair<string, string>("FactionType", "Corp"),
            new KeyValuePair<string, string>("AllianceType", FactionRegistrar.AllianceId),
            new KeyValuePair<string, string>("SpawnMissionChance", "0.1"),
            new KeyValuePair<string, string>("GuardCreatureId", "soldier"),
            new KeyValuePair<string, string>("CEOGuardCreatureId", "rwa_elite"),
            new KeyValuePair<string, string>("AgentCreatureId", "warden"),
            new KeyValuePair<string, string>("CeoMobClassId", string.Empty),
            new KeyValuePair<string, string>("MinQmorphosWhenVictims", "0"),
            new KeyValuePair<string, string>("UseGeneralRewards", "TRUE"),
            new KeyValuePair<string, string>("PortraitsByStrategy", "FALSE"),
            new KeyValuePair<string, string>("ItemDropCategories", FactionRegistrar.FactionId),
            new KeyValuePair<string, string>("CanBeCaptured", "TRUE"),
            new KeyValuePair<string, string>("CanBeTraded", "TRUE")
        };

        internal static string Rewrite(string source)
        {
            if (source == null) throw new ArgumentNullException("source");

            string newline = source.IndexOf("\r\n", StringComparison.Ordinal) >= 0 ? "\r\n" : "\n";
            string[] sourceLines = source.Split(new[] { "\r\n", "\n", "\r" }, StringSplitOptions.None);
            var lines = new List<string>(sourceLines);

            int markerIndex = FindMarker(lines, FactionMarker, 0);
            if (markerIndex < 0)
                throw new InvalidOperationException("The resource does not contain the #factions table.");

            int headerIndex = markerIndex + 1;
            while (headerIndex < lines.Count && string.IsNullOrWhiteSpace(lines[headerIndex]))
                headerIndex++;
            if (headerIndex >= lines.Count)
                throw new InvalidOperationException("The #factions table has no column header.");

            string[] headers = lines[headerIndex].Split('\t');
            int idColumn = FindColumn(headers, "Id");
            if (idColumn < 0)
                throw new InvalidOperationException("The #factions table has no Id column.");

            int endIndex = FindMarker(lines, EndMarker, headerIndex + 1);
            int tableLimit = endIndex >= 0 ? endIndex : lines.Count;

            // A second mod may already have inserted the same row. Never duplicate it.
            for (int i = headerIndex + 1; i < tableLimit; i++)
            {
                if (string.IsNullOrWhiteSpace(lines[i]) || lines[i].TrimStart().StartsWith("#", StringComparison.Ordinal))
                    continue;

                string[] cells = lines[i].Split('\t');
                if (idColumn < cells.Length &&
                    string.Equals(cells[idColumn].Trim(), FactionRegistrar.FactionId, StringComparison.Ordinal))
                    return source;
            }

            var row = new string[headers.Length];
            for (int i = 0; i < row.Length; i++) row[i] = string.Empty;

            for (int i = 0; i < Values.Length; i++)
            {
                int column = FindColumn(headers, Values[i].Key);
                if (column < 0)
                    throw new InvalidOperationException("The #factions table is missing required column '" + Values[i].Key + "'.");
                row[column] = Values[i].Value;
            }

            string recordLine = string.Join("\t", row);
            if (endIndex >= 0)
                lines.Insert(endIndex, recordLine);
            else
                lines.Add(recordLine);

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
