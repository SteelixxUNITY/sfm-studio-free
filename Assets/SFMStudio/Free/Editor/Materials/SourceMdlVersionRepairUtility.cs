// SFM Studio - Copyright (c) 2026 SteelixxUNITY. All rights reserved.
// Licensed, not sold: use is subject to the SFM Studio Terms of Use (TERMS.md).
// Do not redistribute, resell, share keys, or crack / bypass the key check.

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

/// <summary>
/// One-time repair for stale Source MDL importer version checks throughout Assets.
/// It targets only the known Source 1 MDL 48/49-only checks and their error text.
/// </summary>
internal static class SourceMdlVersionRepairUtility
{
    internal static void RepairChecks()
    {
        string assetsRoot = Application.dataPath;
        string[] files = Directory.GetFiles(assetsRoot, "*.cs", SearchOption.AllDirectories);
        List<string> changedFiles = new List<string>();
        List<string> remainingOldMessages = new List<string>();
        int replacementCount = 0;

        foreach (string file in files)
        {
            string original;
            try { original = File.ReadAllText(file); }
            catch (Exception ex)
            {
                Debug.LogWarning("MDL repair: could not read " + file + ": " + ex.Message);
                continue;
            }

            string updated = PatchKnownChecks(original, out int replacements);
            if (replacements > 0 && !string.Equals(original, updated, StringComparison.Ordinal))
            {
                try
                {
                    File.WriteAllText(file, updated, new UTF8Encoding(false));
                    changedFiles.Add(file);
                    replacementCount += replacements;
                }
                catch (Exception ex)
                {
                    Debug.LogError("MDL repair: could not write " + file + ": " + ex.Message);
                }
            }

            if (updated.IndexOf("Source material discovery supports Source 1 MDL versions 44-49", StringComparison.OrdinalIgnoreCase) >= 0 ||
                updated.IndexOf("This importer supports Source 1 MDL versions 44-49", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                remainingOldMessages.Add(file);
            }
        }

        AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);

        if (changedFiles.Count > 0)
        {
            Debug.Log("MDL repair changed " + replacementCount + " check/message occurrence(s) in " + changedFiles.Count + " C# file(s):\n" + string.Join("\n", changedFiles.ToArray()));
        }
        else
        {
            Debug.LogWarning("MDL repair did not find any of the known 48/49-only checks in Assets. This usually means the active importer is outside Assets, is compiled from a prebuilt DLL, or uses a different check. Inspect the paths in the Console and send me the new error.");
        }

        string result = "Patched " + replacementCount + " known version-check/message occurrence(s) in " + changedFiles.Count + " script(s).\n\n";
        if (remainingOldMessages.Count > 0)
        {
            result += "Old 48/49 error text still appears in:\n" + string.Join("\n", remainingOldMessages.ToArray()) + "\n\nOpen these files and inspect their MDL version check.";
        }
        else if (changedFiles.Count > 0)
        {
            result += "The old 48/49-only error text was not found in the scanned Assets scripts. Unity will recompile now. Reimport securitycamera.mdl after compilation.";
        }
        else
        {
            result += "No matching source check was found. Copy the full new Console error so we can target the actual importer.";
        }
        EditorUtility.DisplayDialog("Source MDL Importer Repair", result, "OK");
    }

    private static string PatchKnownChecks(string source, out int replacements)
    {
        replacements = 0;
        string text = source;

        // Support either ordering for the common bool helper form: (version >= 44 && version <= 49).
        text = ReplaceRegex(text,
            @"\b(?<v>[A-Za-z_]\w*)\s*==\s*48\s*\|\|\s*\k<v>\s*==\s*49\b",
            m => "(" + m.Groups["v"].Value + " >= 44 && " + m.Groups["v"].Value + " <= 49)", ref replacements);
        text = ReplaceRegex(text,
            @"\b(?<v>[A-Za-z_]\w*)\s*==\s*49\s*\|\|\s*\k<v>\s*==\s*48\b",
            m => "(" + m.Groups["v"].Value + " >= 44 && " + m.Groups["v"].Value + " <= 49)", ref replacements);

        // Common reject condition: if ((version < 44 || version > 49)).
        text = ReplaceRegex(text,
            @"\b(?<v>[A-Za-z_]\w*)\s*!=\s*48\s*&&\s*\k<v>\s*!=\s*49\b",
            m => "(" + m.Groups["v"].Value + " < 44 || " + m.Groups["v"].Value + " > 49)", ref replacements);
        text = ReplaceRegex(text,
            @"\b(?<v>[A-Za-z_]\w*)\s*!=\s*49\s*&&\s*\k<v>\s*!=\s*48\b",
            m => "(" + m.Groups["v"].Value + " < 44 || " + m.Groups["v"].Value + " > 49)", ref replacements);

        // Common bounded range check that previously rejected versions below 48.
        text = ReplaceRegex(text,
            @"\b(?<v>[A-Za-z_]\w*)\s*<\s*48\s*\|\|\s*\k<v>\s*>\s*49\b",
            m => "(" + m.Groups["v"].Value + " < 44 || " + m.Groups["v"].Value + " > 49)", ref replacements);

        // Update user-facing exception text in the same stale script(s).
        string oldPhrase = "Source 1 MDL versions " + "48 and 49";
        string newPhrase = "Source 1 MDL versions " + "44-49";
        int at = 0;
        while ((at = text.IndexOf(oldPhrase, at, StringComparison.Ordinal)) >= 0)
        {
            text = text.Substring(0, at) + newPhrase + text.Substring(at + oldPhrase.Length);
            at += newPhrase.Length;
            replacements++;
        }

        return text;
    }

    private static string ReplaceRegex(string input, string pattern, MatchEvaluator evaluator, ref int replacements)
    {
        int added = 0;
        string result = Regex.Replace(input, pattern, match =>
        {
            added++;
            return evaluator(match);
        });
        replacements += added;
        return result;
    }
}
