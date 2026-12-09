// SFM Studio - Copyright (c) 2026 SteelixxUNITY. All rights reserved.
// Licensed, not sold: use is subject to the SFM Studio Terms of Use (TERMS.md).
// Do not redistribute, resell, share keys, or crack / bypass the key check.

using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using UnityEngine;

namespace MdlUnityImporter
{
    /// <summary>
    /// Read-only view of the Source game folders that an SFM session or BSP map refers to.
    /// Files are looked up in loose mount folders first, then in BSP pakfiles that were
    /// extracted for this import, then in the mounted VPK archives (tf2_textures_dir.vpk etc.).
    /// Anything that only exists inside an archive is extracted into Library/SourceMountCache,
    /// which is outside Assets/ and never touches the game install.
    /// </summary>
    internal sealed class SourceMountFileSystem
    {
        private readonly List<string> priorityRoots = new List<string>();
        private readonly List<string> looseRoots = new List<string>();
        private readonly List<string> vpkPaths = new List<string>();
        private List<SourceVpkArchive> vpks;
        private readonly Dictionary<string, string> cache = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private readonly bool searchVpks;

        public readonly string CacheRoot;
        public readonly List<string> Warnings = new List<string>();
        public int ExtractedFromVpk { get; private set; }

        public SourceMountFileSystem(IEnumerable<string> roots, bool searchArchives)
        {
            searchVpks = searchArchives;
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            CacheRoot = Path.Combine(projectRoot, "Library", "SourceMountCache", "vpk");
            if (roots == null) return;
            foreach (string root in roots)
            {
                if (string.IsNullOrEmpty(root) || !Directory.Exists(root)) continue;
                string full = Path.GetFullPath(root);
                if (!looseRoots.Contains(full)) looseRoots.Add(full);
                if (!searchArchives) continue;
                try
                {
                    string[] dirs = Directory.GetFiles(full, "*_dir.vpk", SearchOption.TopDirectoryOnly);
                    Array.Sort(dirs, StringComparer.OrdinalIgnoreCase);
                    for (int i = 0; i < dirs.Length; i++) vpkPaths.Add(dirs[i]);
                }
                catch { }
            }
        }

        /// <summary>All folders that can contain loose files, highest priority first (pakfiles, mounts, VPK cache).</summary>
        public string[] AllRoots
        {
            get
            {
                List<string> all = new List<string>(priorityRoots);
                all.AddRange(looseRoots);
                if (searchVpks) all.Add(CacheRoot);
                return all.ToArray();
            }
        }

        public int VpkCount { get { return vpkPaths.Count; } }

        /// <summary>Adds a folder searched before every other mount (used for extracted BSP pakfiles).</summary>
        public void AddPriorityRoot(string root)
        {
            if (string.IsNullOrEmpty(root) || !Directory.Exists(root)) return;
            string full = Path.GetFullPath(root);
            if (!priorityRoots.Contains(full)) priorityRoots.Insert(0, full);
            cache.Clear();
        }

        /// <summary>Returns an absolute path for a game-relative file (e.g. "materials/foo.vmt"), extracting it from a VPK if needed.</summary>
        public string Find(string relative)
        {
            string normalized = Normalize(relative);
            if (string.IsNullOrEmpty(normalized)) return null;
            string cached;
            if (cache.TryGetValue(normalized, out cached)) return cached;

            string result = FindLoose(priorityRoots, normalized) ?? FindLoose(looseRoots, normalized);
            if (result == null && searchVpks) result = ExtractFromVpk(normalized);
            cache[normalized] = result;
            return result;
        }

        public bool Exists(string relative) { return Find(relative) != null; }

        /// <summary>Returns the mount-relative path ("models/x.mdl") for an absolute file path inside any known root.</summary>
        public string GetRelative(string absolutePath)
        {
            if (string.IsNullOrEmpty(absolutePath)) return null;
            string file = Path.GetFullPath(absolutePath).Replace('\\', '/');
            foreach (string root in AllRoots)
            {
                string prefix = Path.GetFullPath(root).Replace('\\', '/').TrimEnd('/') + "/";
                if (file.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return file.Substring(prefix.Length);
            }
            return null;
        }

        private static string FindLoose(List<string> roots, string normalized)
        {
            string platform = normalized.Replace('/', Path.DirectorySeparatorChar);
            for (int i = 0; i < roots.Count; i++)
            {
                string candidate = Path.Combine(roots[i], platform);
                if (File.Exists(candidate)) return Path.GetFullPath(candidate);
            }
            return null;
        }

        private string ExtractFromVpk(string normalized)
        {
            EnsureVpksLoaded();
            for (int i = 0; i < vpks.Count; i++)
            {
                byte[] data;
                if (!vpks[i].TryRead(normalized, out data)) continue;
                string destination = Path.Combine(CacheRoot, normalized.Replace('/', Path.DirectorySeparatorChar));
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(destination));
                    if (!File.Exists(destination) || new FileInfo(destination).Length != data.Length)
                        File.WriteAllBytes(destination, data);
                    ExtractedFromVpk++;
                    return destination;
                }
                catch (Exception exception)
                {
                    Warnings.Add("Could not extract " + normalized + " from " + Path.GetFileName(vpks[i].DirectoryPath) + ": " + exception.Message);
                    return null;
                }
            }
            return null;
        }

        private void EnsureVpksLoaded()
        {
            if (vpks != null) return;
            vpks = new List<SourceVpkArchive>();
            for (int i = 0; i < vpkPaths.Count; i++)
            {
                try { vpks.Add(SourceVpkArchive.Open(vpkPaths[i])); }
                catch (Exception exception)
                {
                    Warnings.Add("Skipped VPK " + Path.GetFileName(vpkPaths[i]) + ": " + exception.Message);
                }
            }
        }

        public static string Normalize(string relative)
        {
            if (string.IsNullOrWhiteSpace(relative)) return null;
            string value = relative.Trim().Trim('"').Replace('\\', '/');
            while (value.StartsWith("./", StringComparison.Ordinal)) value = value.Substring(2);
            value = value.TrimStart('/');
            while (value.Contains("//")) value = value.Replace("//", "/");
            if (value.Length == 0 || value.Contains("..")) return null;
            return value;
        }

        /// <summary>
        /// Extracts a BSP pakfile lump (a zip archive) into a folder so it can be mounted as a
        /// priority root. Stored and deflated entries are supported; LZMA entries are reported.
        /// </summary>
        public static int ExtractZip(byte[] data, int offset, int length, string destinationRoot, List<string> warnings)
        {
            if (data == null || length < 22) return 0;
            int end = offset + length;
            int eocd = -1;
            for (int i = end - 22; i >= Math.Max(offset, end - 65557); i--)
            {
                if (ReadU32(data, i) == 0x06054b50u) { eocd = i; break; }
            }
            if (eocd < 0) { warnings.Add("BSP pakfile has no zip directory."); return 0; }

            int entryCount = ReadU16(data, eocd + 10);
            int centralOffset = (int)ReadU32(data, eocd + 16);
            // BSP pakfile offsets are relative to the start of the lump.
            int at = offset + centralOffset;
            if (at < offset || at >= end) at = centralOffset;
            int extracted = 0;
            int unsupported = 0;
            string fullRoot = Path.GetFullPath(destinationRoot).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            for (int n = 0; n < entryCount && at + 46 <= data.Length; n++)
            {
                if (ReadU32(data, at) != 0x02014b50u) break;
                int method = ReadU16(data, at + 10);
                int compressedSize = (int)ReadU32(data, at + 20);
                int size = (int)ReadU32(data, at + 24);
                int nameLength = ReadU16(data, at + 28);
                int extraLength = ReadU16(data, at + 30);
                int commentLength = ReadU16(data, at + 32);
                int localOffset = (int)ReadU32(data, at + 42);
                string name = Encoding.UTF8.GetString(data, at + 46, nameLength).Replace('\\', '/');
                at += 46 + nameLength + extraLength + commentLength;

                string normalized = Normalize(name);
                if (string.IsNullOrEmpty(normalized) || normalized.EndsWith("/", StringComparison.Ordinal)) continue;
                int local = offset + localOffset;
                if (local + 30 > data.Length || ReadU32(data, local) != 0x04034b50u) continue;
                int dataStart = local + 30 + ReadU16(data, local + 26) + ReadU16(data, local + 28);
                if (dataStart + compressedSize > data.Length) continue;

                string destination = Path.GetFullPath(Path.Combine(destinationRoot, normalized.Replace('/', Path.DirectorySeparatorChar)));
                if (!destination.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase)) continue;
                try
                {
                    byte[] bytes;
                    if (method == 0)
                    {
                        bytes = new byte[compressedSize];
                        Buffer.BlockCopy(data, dataStart, bytes, 0, compressedSize);
                    }
                    else if (method == 8)
                    {
                        using (MemoryStream input = new MemoryStream(data, dataStart, compressedSize))
                        using (DeflateStream inflate = new DeflateStream(input, CompressionMode.Decompress))
                        using (MemoryStream output = new MemoryStream(Math.Max(16, size)))
                        {
                            inflate.CopyTo(output);
                            bytes = output.ToArray();
                        }
                    }
                    else { unsupported++; continue; }

                    Directory.CreateDirectory(Path.GetDirectoryName(destination));
                    if (!File.Exists(destination) || new FileInfo(destination).Length != bytes.Length)
                        File.WriteAllBytes(destination, bytes);
                    extracted++;
                }
                catch (Exception exception)
                {
                    warnings.Add("Could not extract packed map file " + normalized + ": " + exception.Message);
                }
            }
            if (unsupported > 0)
                warnings.Add(unsupported + " packed map file(s) use an unsupported zip compression (LZMA) and were skipped.");
            return extracted;
        }

        private static uint ReadU32(byte[] d, int o) { return (uint)(d[o] | (d[o + 1] << 8) | (d[o + 2] << 16) | (d[o + 3] << 24)); }
        private static int ReadU16(byte[] d, int o) { return d[o] | (d[o + 1] << 8); }
    }

    /// <summary>Minimal Valve VPK (version 1 and 2) directory reader.</summary>
    internal sealed class SourceVpkArchive
    {
        private struct Entry
        {
            public ushort ArchiveIndex;
            public uint Offset;
            public uint Length;
            public byte[] Preload;
        }

        private readonly Dictionary<string, Entry> entries = new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);
        private string archiveBase;
        private long embeddedDataStart;
        public string DirectoryPath { get; private set; }

        public static SourceVpkArchive Open(string dirPath)
        {
            SourceVpkArchive archive = new SourceVpkArchive { DirectoryPath = dirPath };
            string fileName = Path.GetFileName(dirPath);
            archive.archiveBase = Path.Combine(Path.GetDirectoryName(dirPath), fileName.Substring(0, fileName.Length - "_dir.vpk".Length));

            using (FileStream stream = File.OpenRead(dirPath))
            using (BinaryReader reader = new BinaryReader(stream))
            {
                if (reader.ReadUInt32() != 0x55aa1234u) throw new InvalidDataException("not a VPK directory file");
                uint version = reader.ReadUInt32();
                uint treeSize = reader.ReadUInt32();
                int headerSize = 12;
                if (version == 2)
                {
                    reader.ReadBytes(16);
                    headerSize = 28;
                }
                else if (version != 1) throw new InvalidDataException("unsupported VPK version " + version);
                archive.embeddedDataStart = headerSize + (long)treeSize;
                byte[] tree = reader.ReadBytes((int)treeSize);
                archive.ParseTree(tree);
            }
            return archive;
        }

        private void ParseTree(byte[] tree)
        {
            int at = 0;
            while (at < tree.Length)
            {
                string extension = ReadString(tree, ref at);
                if (extension.Length == 0) break;
                while (at < tree.Length)
                {
                    string directory = ReadString(tree, ref at);
                    if (directory.Length == 0) break;
                    while (at < tree.Length)
                    {
                        string name = ReadString(tree, ref at);
                        if (name.Length == 0) break;
                        if (at + 18 > tree.Length) return;
                        // crc(4) preload(2) archive(2) offset(4) length(4) terminator(2)
                        int preloadBytes = tree[at + 4] | (tree[at + 5] << 8);
                        Entry entry = new Entry
                        {
                            ArchiveIndex = (ushort)(tree[at + 6] | (tree[at + 7] << 8)),
                            Offset = BitConverter.ToUInt32(tree, at + 8),
                            Length = BitConverter.ToUInt32(tree, at + 12)
                        };
                        at += 18;
                        if (preloadBytes > 0)
                        {
                            if (at + preloadBytes > tree.Length) return;
                            entry.Preload = new byte[preloadBytes];
                            Buffer.BlockCopy(tree, at, entry.Preload, 0, preloadBytes);
                            at += preloadBytes;
                        }
                        string path = directory == " " ? name : directory + "/" + name;
                        if (extension != " ") path += "." + extension;
                        entries[path.ToLowerInvariant()] = entry;
                    }
                }
            }
        }

        public bool TryRead(string relative, out byte[] data)
        {
            data = null;
            Entry entry;
            if (!entries.TryGetValue(relative.ToLowerInvariant(), out entry)) return false;
            int preload = entry.Preload != null ? entry.Preload.Length : 0;
            data = new byte[preload + entry.Length];
            if (preload > 0) Buffer.BlockCopy(entry.Preload, 0, data, 0, preload);
            if (entry.Length == 0) return true;

            string path;
            long position;
            if (entry.ArchiveIndex == 0x7fff)
            {
                path = DirectoryPath;
                position = embeddedDataStart + entry.Offset;
            }
            else
            {
                path = archiveBase + "_" + entry.ArchiveIndex.ToString("000") + ".vpk";
                position = entry.Offset;
            }
            if (!File.Exists(path)) { data = null; return false; }
            using (FileStream stream = File.OpenRead(path))
            {
                stream.Position = position;
                int read = 0;
                while (read < entry.Length)
                {
                    int n = stream.Read(data, preload + read, (int)entry.Length - read);
                    if (n <= 0) { data = null; return false; }
                    read += n;
                }
            }
            return true;
        }

        private static string ReadString(byte[] data, ref int at)
        {
            int start = at;
            while (at < data.Length && data[at] != 0) at++;
            string value = Encoding.UTF8.GetString(data, start, at - start);
            at++;
            return value;
        }
    }
}
