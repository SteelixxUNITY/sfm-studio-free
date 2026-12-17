// SFM Studio - Copyright (c) 2026 SteelixxUNITY. All rights reserved.
// Licensed, not sold: use is subject to the SFM Studio Terms of Use (TERMS.md).
// Do not redistribute, resell, share keys, or crack / bypass the key check.

using System;
using System.IO;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace MdlUnityImporter
{
    /// <summary>Imports common Source 1 VTF texture formats as Unity Texture2D assets.</summary>
    // 8: mipmaps + GPU compression (DXT1/DXT5/BC6H) + not CPU-readable. Version 7 stored every VTF as raw
    //    RGBA32 without mips (4 bytes a pixel, kept twice in memory): one avatar went over VRChat's 500 MB limit.
    [ScriptedImporter(8, "vtf")]
    public sealed class SourceVtfImporter : ScriptedImporter
    {
        public enum VtfCompression
        {
            [Tooltip("DXT1 / DXT5 (BC6H for HDR): 4-8x smaller than raw. The default, and what VRChat wants.")]
            Compressed,
            [Tooltip("BC7 (BC6H for HDR): sharper colour, twice the size of DXT1.")]
            HighQuality,
            [Tooltip("Raw RGBA32 like SFM Studio 1.0.30 and earlier. Big: only for pixel-exact UI / LUT textures.")]
            Uncompressed
        }

        [Tooltip("Largest width / height kept. Bigger VTFs are scaled down (VRChat: 2048 is plenty for most models).")]
        public int maxSize = 4096;
        public VtfCompression compression = VtfCompression.Compressed;
        [Tooltip("Mipmaps: no shimmering at a distance, faster to draw. Costs 33% more memory.")]
        public bool mipmaps = true;
        [Tooltip("Keep a CPU copy of the pixels (doubles memory). Only scripts that read pixels need it.")]
        public bool readable;

        public override void OnImportAsset(AssetImportContext context)
        {
            try
            {
                SourceVtfAtlasImage image = SourceVtfImage.ReadAtlas(File.ReadAllBytes(context.assetPath));
                bool isHdr = image.HdrPixels != null;
                bool linear = isHdr || image.IsVectorData || (image.IsNormalMap && LooksLikeNormalMapName(context.assetPath));
                int width = image.Width, height = image.Height;
                Color32[] pixels = image.Pixels;
                Color[] hdrPixels = image.HdrPixels;
                int limit = Mathf.Clamp(Mathf.NextPowerOfTwo(Mathf.Max(32, maxSize)), 32, 16384);
                while (width > limit || height > limit)
                {
                    if (isHdr) hdrPixels = HalveHdr(hdrPixels, ref width, ref height);
                    else pixels = Halve(pixels, ref width, ref height);
                }
                bool mips = mipmaps && !image.IsVectorData;
                Texture2D texture = new Texture2D(width, height, isHdr ? TextureFormat.RGBAHalf : TextureFormat.RGBA32, mips, linear)
                {
                    name = Path.GetFileNameWithoutExtension(context.assetPath),
                    wrapMode = TextureWrapMode.Repeat,
                    filterMode = mips ? FilterMode.Trilinear : FilterMode.Bilinear,
                    anisoLevel = mips ? 4 : 1
                };
                if (isHdr) texture.SetPixels(hdrPixels);
                else texture.SetPixels32(pixels);
                texture.Apply(mips, false);
                // DXT / BC needs sizes in multiples of 4. DuDv / vector data stays raw: compression bends the offsets.
                if (compression != VtfCompression.Uncompressed && !image.IsVectorData && width % 4 == 0 && height % 4 == 0)
                {
                    TextureFormat target = isHdr ? TextureFormat.BC6H
                        : compression == VtfCompression.HighQuality ? TextureFormat.BC7
                        : HasAlpha(pixels) ? TextureFormat.DXT5 : TextureFormat.DXT1;
                    EditorUtility.CompressTexture(texture, target, TextureCompressionQuality.Normal);
                }
                if (!readable) texture.Apply(false, true);
                context.AddObjectToAsset("texture", texture);
                context.SetMainObject(texture);
                int columns = image.Columns;
                int rows = image.Rows;
                int frames = image.Frames;
                if (frames <= 1 && SourceMaterialImportUtility.TryInferSpriteSheetGrid(image.Pixels, image.Width, image.Height, out columns, out rows))
                    frames = columns * rows;
                if (frames > 1)
                {
                    int sourceFrames = image.SourceFrames > 1 ? image.SourceFrames : frames;
                    string metadata = "{\"frames\":" + frames + ",\"columns\":" + columns + ",\"rows\":" + rows +
                        ",\"sourceFrames\":" + sourceFrames + "}";
                    context.AddObjectToAsset("source_vtf_atlas", new TextAsset(metadata) { name = "SourceVtfAtlasMetadata" });
                }
                if (image.IsLowResolutionFallback)
                    context.LogImportWarning("This VTF contains only a low-resolution preview image; Unity imported that preview.");
            }
            catch (Exception exception)
            {
                context.LogImportError("Source VTF texture import failed: " + exception.Message);
            }
        }

        private static bool HasAlpha(Color32[] pixels)
        {
            if (pixels == null) return false;
            for (int i = 0; i < pixels.Length; i++) if (pixels[i].a < 250) return true;
            return false;
        }

        /// <summary>Box-filters to half size (an odd side keeps its size).</summary>
        private static Color32[] Halve(Color32[] src, ref int width, ref int height)
        {
            int w = Mathf.Max(1, width / 2), h = Mathf.Max(1, height / 2);
            int sx = width > 1 ? 2 : 1, sy = height > 1 ? 2 : 1;
            Color32[] dst = new Color32[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int r = 0, g = 0, b = 0, a = 0, n = 0;
                for (int dy = 0; dy < sy; dy++)
                for (int dx = 0; dx < sx; dx++)
                {
                    Color32 c = src[(y * sy + dy) * width + x * sx + dx];
                    r += c.r; g += c.g; b += c.b; a += c.a; n++;
                }
                dst[y * w + x] = new Color32((byte)(r / n), (byte)(g / n), (byte)(b / n), (byte)(a / n));
            }
            width = w; height = h;
            return dst;
        }

        private static Color[] HalveHdr(Color[] src, ref int width, ref int height)
        {
            int w = Mathf.Max(1, width / 2), h = Mathf.Max(1, height / 2);
            int sx = width > 1 ? 2 : 1, sy = height > 1 ? 2 : 1;
            Color[] dst = new Color[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                Color sum = Color.clear;
                for (int dy = 0; dy < sy; dy++)
                for (int dx = 0; dx < sx; dx++) sum += src[(y * sy + dy) * width + x * sx + dx];
                dst[y * w + x] = sum / (sx * sy);
            }
            width = w; height = h;
            return dst;
        }

        // The VTF "normal map" flag is only a mip-generation hint and is often left on colour textures,
        // so a VTF opened on its own counts as a normal map only when its name says so too.
        internal static bool LooksLikeNormalMapName(string path)
        {
            string name = Path.GetFileNameWithoutExtension(path ?? string.Empty).ToLowerInvariant();
            if (name.Contains("normal") || name.Contains("bump") || name.Contains("nrm") || name.Contains("_nm") ||
                name.Contains("ssbump") || name.EndsWith("_n") || name.EndsWith("_nout") || name.EndsWith("_norm") ||
                name.Contains("_n_") || name.EndsWith("_ddn"))
                return true;
            return false;
        }
    }

    internal sealed class SourceVtfAtlasImage
    {
        public int Width;
        public int Height;
        public int Frames;
        /// <summary>Animation frames in the VTF; differs from Frames when the atlas was resampled.</summary>
        public int SourceFrames;
        public int Columns;
        public int Rows;
        public Color32[] Pixels;
        public Color[] HdrPixels;
        public bool IsNormalMap;
        /// <summary>UV88 DuDv / vector data: signed offsets stored biased (0.5 = no offset), always linear.</summary>
        public bool IsVectorData;
        public bool IsLowResolutionFallback;
    }

    internal sealed class SourceVtfImage
    {
        public int Width;
        public int Height;
        public int FrameCount;
        public Color32[] Pixels;
        public Color[] HdrPixels;
        public bool IsNormalMap;
        public bool IsVectorData;
        public bool IsLowResolutionFallback;

        private readonly byte[] data;
        private SourceVtfImage(byte[] source) { data = source; }

        public static SourceVtfImage Read(byte[] bytes)
        {
            return Read(bytes, 0);
        }

        public static SourceVtfImage Read(byte[] bytes, int frameIndex)
        {
            return Read(bytes, frameIndex, 0);
        }

        /// <summary>True when the VTF is a cubemap (Source $envmap texture).</summary>
        public static bool IsCubemap(byte[] bytes)
        {
            return bytes != null && bytes.Length >= 64 && ReadAscii(bytes, 0, 4) == "VTF\0" &&
                (I32(bytes, 20) & 0x00004000) != 0;
        }

        /// <summary>
        /// Reads the six faces of a cubemap VTF in Source order: right, left, back, front, up, down,
        /// which is +X, -X, +Y, -Y, +Z, -Z in Source world space. Returns null for a non-cubemap.
        /// </summary>
        public static SourceVtfImage[] ReadCubeFaces(byte[] bytes)
        {
            if (!IsCubemap(bytes)) return null;
            SourceVtfImage[] faces = new SourceVtfImage[6];
            for (int i = 0; i < 6; i++)
            {
                faces[i] = Read(bytes, 0, i);
                if (faces[i].IsLowResolutionFallback) return null;
            }
            return faces;
        }

        private static SourceVtfImage Read(byte[] bytes, int frameIndex, int faceIndex)
        {
            if (bytes == null || bytes.Length < 64 || ReadAscii(bytes, 0, 4) != "VTF\0")
                throw new InvalidDataException("The file does not have a valid VTF header.");

            int major = I32(bytes, 4);
            int minor = I32(bytes, 8);
            int headerSize = I32(bytes, 12);
            if (major != 7 || minor < 0 || minor > 5)
                throw new InvalidDataException("This importer supports VTF versions 7.0 through 7.5.");
            if (headerSize < 64 || headerSize > bytes.Length)
                throw new InvalidDataException("The VTF header size is invalid.");

            int width = U16(bytes, 16);
            int height = U16(bytes, 18);
            int frames = U16(bytes, 24);
            int flags = I32(bytes, 20);
            // VTF 7.x header layout: bumpScale at 48, imageFormat at 52,
            // mip count at 56, low-res format at 57, and low-res dimensions at 61/62.
            int format = I32(bytes, 52);
            int mipCount = bytes[56];
            int depth = minor >= 2 ? U16(bytes, 63) : 1;
            int lowFormat = I32(bytes, 57);
            int lowWidth = bytes[61];
            int lowHeight = bytes[62];
            if (width < 1 || height < 1 || width > 8192 || height > 8192 || (long)width * height > 16777216 || frames < 1 || depth > 1)
                throw new InvalidDataException("Invalid dimensions, animation frames, or unsupported volume texture.");
            if (mipCount < 1 || mipCount > 16)
                throw new InvalidDataException("The VTF mip count is invalid.");

            int faces = (flags & 0x00004000) == 0 ? 1 : (minor >= 5 ? 6 : 7);
            VtfImageSource imageSource = FindImageDataSource(bytes, minor, headerSize, lowFormat, lowWidth, lowHeight);
            int availableFrames = imageSource.IsLowResolution ? 1 : frames;
            if (frameIndex < 0 || frameIndex >= availableFrames)
                throw new InvalidDataException("The requested VTF animation frame is outside the texture's frame range.");
            long imageDataOffset = imageSource.Offset;
            if (!imageSource.IsLowResolution)
            {
                for (int diskMip = mipCount - 1; diskMip > 0; diskMip--)
                {
                    int mipWidth = Math.Max(1, width >> diskMip);
                    int mipHeight = Math.Max(1, height >> diskMip);
                    imageDataOffset += (long)MipSize(mipWidth, mipHeight, format) * frames * faces;
                }
            }
            int topMipSize = MipSize(imageSource.Width, imageSource.Height, imageSource.Format);
            if (faceIndex < 0 || faceIndex >= faces)
                throw new InvalidDataException("The requested VTF cubemap face does not exist.");
            if (!imageSource.IsLowResolution)
                imageDataOffset += (long)frameIndex * topMipSize * faces + (long)faceIndex * topMipSize;
            if (imageDataOffset < 0 || imageDataOffset + topMipSize > bytes.Length)
                throw new InvalidDataException("The VTF image data is truncated or its format is unsupported.");

            SourceVtfImage result = new SourceVtfImage(bytes)
            {
                Width = imageSource.Width,
                Height = imageSource.Height,
                FrameCount = availableFrames,
                IsNormalMap = (flags & 0x00000080) != 0 || imageSource.Format == 22,
                IsVectorData = imageSource.Format == 22,
                IsLowResolutionFallback = imageSource.IsLowResolution
            };
            result.Pixels = new Color32[checked(imageSource.Width * imageSource.Height)];
            if (imageSource.Format == 24) result.HdrPixels = new Color[checked(imageSource.Width * imageSource.Height)];
            result.Decode((int)imageDataOffset, imageSource.Format);
            return result;
        }

        public static SourceVtfAtlasImage ReadAtlas(byte[] bytes)
        {
            SourceVtfImage first = Read(bytes);
            int frames = first.FrameCount;
            int columns, rows;
            ChooseAtlasGrid(frames, first.Width, first.Height, out columns, out rows);
            int atlasWidth = checked(first.Width * columns);
            int atlasHeight = checked(first.Height * rows);
            if (atlasWidth > 8192 || atlasHeight > 8192 || (long)atlasWidth * atlasHeight > 16777216)
                throw new InvalidDataException("The VTF animation atlas would exceed the safe 8192-pixel/16-megapixel import limit. Use a lower-resolution texture or fewer animation frames.");

            SourceVtfImage[] sourceFrames = new SourceVtfImage[frames];
            sourceFrames[0] = first;
            for (int frameIndex = 1; frameIndex < frames; frameIndex++)
                sourceFrames[frameIndex] = Read(bytes, frameIndex);

            // Every grid cell must hold a frame: flipbook shaders that play columns x rows cells would
            // otherwise flash the empty cell once per loop. When the frame count has no tidy grid
            // (29 frames -> 6x5 = 30 cells), the loop is resampled over all cells by blending
            // neighbouring frames; the metadata keeps the source count so playback speed is unchanged.
            int cells = columns * rows;
            bool renormalize = first.IsNormalMap && !first.IsVectorData;
            Color32[] atlasPixels = new Color32[checked(atlasWidth * atlasHeight)];
            Color[] atlasHdrPixels = first.HdrPixels == null ? null : new Color[checked(atlasWidth * atlasHeight)];
            int tilePixels = first.Width * first.Height;
            Color32[] cellPixels = new Color32[tilePixels];
            Color[] cellHdr = atlasHdrPixels == null ? null : new Color[tilePixels];
            for (int cell = 0; cell < cells; cell++)
            {
                Color32[] pixels;
                Color[] hdr;
                if (cells == frames)
                {
                    pixels = sourceFrames[cell].Pixels;
                    hdr = sourceFrames[cell].HdrPixels;
                }
                else
                {
                    double time = (double)cell * frames / cells;
                    int a = Math.Min(frames - 1, (int)Math.Floor(time));
                    int b = (a + 1) % frames;
                    float t = (float)(time - a);
                    BlendFrames(sourceFrames[a], sourceFrames[b], t, renormalize, cellPixels, cellHdr);
                    pixels = cellPixels;
                    hdr = cellHdr;
                }

                int tileX = cell % columns;
                int tileY = cell / columns;
                for (int y = 0; y < first.Height; y++)
                {
                    Array.Copy(pixels, y * first.Width, atlasPixels,
                        (tileY * first.Height + y) * atlasWidth + tileX * first.Width, first.Width);
                    if (atlasHdrPixels != null && hdr != null)
                        Array.Copy(hdr, y * first.Width, atlasHdrPixels,
                            (tileY * first.Height + y) * atlasWidth + tileX * first.Width, first.Width);
                }
            }

            return new SourceVtfAtlasImage
            {
                Width = atlasWidth,
                Height = atlasHeight,
                Frames = cells,
                SourceFrames = frames,
                Columns = columns,
                Rows = rows,
                Pixels = atlasPixels,
                HdrPixels = atlasHdrPixels,
                IsNormalMap = first.IsNormalMap,
                IsVectorData = first.IsVectorData,
                IsLowResolutionFallback = first.IsLowResolutionFallback
            };
        }

        /// <summary>
        /// Picks a frame grid with no empty cells when one exists that is not too stretched
        /// (24 -> 6x4, 8 -> 4x2); otherwise the near-square grid that is then filled by resampling.
        /// </summary>
        private static void ChooseAtlasGrid(int frames, int width, int height, out int columns, out int rows)
        {
            columns = Mathf.CeilToInt(Mathf.Sqrt(frames));
            rows = Mathf.CeilToInt(frames / (float)columns);
            if (frames <= 1 || columns * rows == frames) return;
            float bestAspect = float.MaxValue;
            for (int c = 1; c <= frames; c++)
            {
                if (frames % c != 0) continue;
                int r = frames / c;
                long w = (long)width * c, h = (long)height * r;
                if (w > 8192 || h > 8192 || w * h > 16777216) continue;
                float aspect = Mathf.Max(w, h) / (float)Mathf.Max(1L, Math.Min(w, h));
                if (aspect > 4f || aspect >= bestAspect) continue;
                bestAspect = aspect;
                columns = c;
                rows = r;
            }
        }

        private static void BlendFrames(SourceVtfImage a, SourceVtfImage b, float t, bool renormalize,
            Color32[] output, Color[] hdrOutput)
        {
            Color32[] pa = a.Pixels, pb = b.Pixels;
            for (int i = 0; i < output.Length; i++)
            {
                Color32 ca = pa[i], cb = pb[i];
                float r = ca.r + (cb.r - ca.r) * t;
                float g = ca.g + (cb.g - ca.g) * t;
                float bl = ca.b + (cb.b - ca.b) * t;
                float al = ca.a + (cb.a - ca.a) * t;
                if (renormalize)
                {
                    float nx = r / 127.5f - 1f, ny = g / 127.5f - 1f, nz = bl / 127.5f - 1f;
                    float length = Mathf.Sqrt(nx * nx + ny * ny + nz * nz);
                    if (length > 1e-4f)
                    {
                        r = (nx / length + 1f) * 127.5f;
                        g = (ny / length + 1f) * 127.5f;
                        bl = (nz / length + 1f) * 127.5f;
                    }
                }
                output[i] = new Color32((byte)Mathf.Clamp(Mathf.RoundToInt(r), 0, 255), (byte)Mathf.Clamp(Mathf.RoundToInt(g), 0, 255),
                    (byte)Mathf.Clamp(Mathf.RoundToInt(bl), 0, 255), (byte)Mathf.Clamp(Mathf.RoundToInt(al), 0, 255));
            }
            if (hdrOutput != null && a.HdrPixels != null && b.HdrPixels != null)
                for (int i = 0; i < hdrOutput.Length; i++)
                    hdrOutput[i] = Color.LerpUnclamped(a.HdrPixels[i], b.HdrPixels[i], t);
        }

        private static VtfImageSource FindImageDataSource(byte[] bytes, int minor, int headerSize, int lowFormat, int lowWidth, int lowHeight)
        {
            if (minor >= 3)
            {
                const int resourceTableStart = 80;
                const int numResourcesOffset = 68;
                if (bytes.Length < resourceTableStart || headerSize < resourceTableStart)
                    throw new InvalidDataException("The VTF 7.3+ resource table is missing.");
                int resourceCount = I32(bytes, numResourcesOffset);
                if (resourceCount < 0 || resourceCount > 32 || resourceTableStart + resourceCount * 8 > bytes.Length)
                    throw new InvalidDataException("The VTF resource table is invalid.");
                int firstResourceDataOffset = Math.Max(headerSize, resourceTableStart + resourceCount * 8);
                int highResolutionOffset = -1;
                bool highResolutionHasData = false;
                int lowResolutionOffset = -1;
                bool lowResolutionHasData = false;
                for (int i = 0; i < resourceCount; i++)
                {
                    int entry = resourceTableStart + i * 8;
                    int resourceOffset = I32(bytes, entry + 4);
                    bool hasDataChunk = (bytes[entry + 3] & 0x02) == 0;
                    if (bytes[entry] == 0x30 && bytes[entry + 1] == 0 && bytes[entry + 2] == 0)
                    {
                        highResolutionOffset = resourceOffset;
                        highResolutionHasData = hasDataChunk;
                    }
                    else if (bytes[entry] == 0x01 && bytes[entry + 1] == 0 && bytes[entry + 2] == 0)
                    {
                        lowResolutionOffset = resourceOffset;
                        lowResolutionHasData = hasDataChunk;
                    }
                }

                if (highResolutionHasData && highResolutionOffset >= firstResourceDataOffset && highResolutionOffset < bytes.Length)
                    return new VtfImageSource(highResolutionOffset, U16(bytes, 16), U16(bytes, 18), I32(bytes, 52), false);

                // Some Source VTFs intentionally contain only the small preview image. Import
                // that image so the referenced texture still resolves instead of failing the
                // whole model/material import.
                int lowResolutionSize = lowFormat < 0 || lowWidth == 0 || lowHeight == 0
                    ? 0
                    : MipSize(lowWidth, lowHeight, lowFormat);
                if (lowResolutionHasData && lowResolutionOffset >= firstResourceDataOffset &&
                    (long)lowResolutionOffset + lowResolutionSize <= bytes.Length && lowResolutionSize > 0)
                    return new VtfImageSource(lowResolutionOffset, lowWidth, lowHeight, lowFormat, true);

                string reason = highResolutionOffset >= 0
                    ? "The VTF has no readable high-resolution image or low-resolution preview resource."
                    : "The VTF has no high-resolution image resource or usable low-resolution preview.";
                throw new InvalidDataException(reason);
            }

            int lowResSize = lowFormat < 0 || lowWidth == 0 || lowHeight == 0 ? 0 : MipSize(lowWidth, lowHeight, lowFormat);
            long offsetAfterLowRes = (long)headerSize + lowResSize;
            if (offsetAfterLowRes > bytes.Length)
                throw new InvalidDataException("The VTF low-resolution image is truncated.");
            return new VtfImageSource((int)offsetAfterLowRes, U16(bytes, 16), U16(bytes, 18), I32(bytes, 52), false);
        }

        private struct VtfImageSource
        {
            public readonly int Offset;
            public readonly int Width;
            public readonly int Height;
            public readonly int Format;
            public readonly bool IsLowResolution;

            public VtfImageSource(int offset, int width, int height, int format, bool isLowResolution)
            {
                Offset = offset;
                Width = width;
                Height = height;
                Format = format;
                IsLowResolution = isLowResolution;
            }
        }

        private void Decode(int offset, int format)
        {
            switch (format)
            {
                case 0: DecodePixels(offset, 4, (p, i) => new Color32(data[p], data[p + 1], data[p + 2], data[p + 3])); break; // RGBA8888
                case 1: DecodePixels(offset, 4, (p, i) => new Color32(data[p + 3], data[p + 2], data[p + 1], data[p])); break; // ABGR8888
                case 2: DecodePixels(offset, 3, (p, i) => new Color32(data[p], data[p + 1], data[p + 2], 255)); break; // RGB888
                case 3: DecodePixels(offset, 3, (p, i) => new Color32(data[p + 2], data[p + 1], data[p], 255)); break; // BGR888
                case 4: DecodePixels(offset, 2, (p, i) => Decode565(U16(data, p), false)); break; // RGB565
                case 5: DecodePixels(offset, 1, (p, i) => new Color32(data[p], data[p], data[p], 255)); break; // I8
                case 6: DecodePixels(offset, 2, (p, i) => new Color32(data[p], data[p], data[p], data[p + 1])); break; // IA88
                case 8: DecodePixels(offset, 1, (p, i) => new Color32(255, 255, 255, data[p])); break; // A8
                case 11: DecodePixels(offset, 4, (p, i) => new Color32(data[p + 1], data[p + 2], data[p + 3], data[p])); break; // ARGB8888
                case 12: DecodePixels(offset, 4, (p, i) => new Color32(data[p + 2], data[p + 1], data[p], data[p + 3])); break; // BGRA8888
                case 13: DecodeDxt(offset, false, 1); break;
                case 14: DecodeDxt(offset, false, 2); break;
                case 15: DecodeDxt(offset, false, 3); break;
                case 16: DecodePixels(offset, 4, (p, i) => new Color32(data[p + 2], data[p + 1], data[p], 255)); break; // BGRX8888
                case 17: DecodePixels(offset, 2, (p, i) => Decode565(U16(data, p), true)); break; // BGR565
                case 18: Decode5551(offset, false); break; // BGRX5551
                case 19: Decode4444(offset); break; // BGRA4444
                case 20: DecodeDxt(offset, true, 1); break; // DXT1 one-bit alpha
                case 21: Decode5551(offset, true); break; // BGRA5551
                case 22: DecodePixels(offset, 2, (p, i) => new Color32((byte)(data[p] ^ 0x80), (byte)(data[p + 1] ^ 0x80), 255, 255)); break; // UV88 DuDv: SIGNED bytes (D3DFMT_V8U8) -> biased, 128 = no offset
                case 24: DecodeRgba16F(offset); break; // RGBA16161616F
                default: throw new InvalidDataException("Unsupported VTF image format " + format + ". The VTF high-resolution image format is read from the standard VTF header field. Common RGBA/BGRA, UV88 vector, and DXT1/3/5 formats are supported.");
            }
        }

        private void DecodeRgba16F(int offset)
        {
            for (int i = 0; i < Pixels.Length; i++)
            {
                int source = offset + i * 8;
                if (source < 0 || source + 8 > data.Length)
                    throw new InvalidDataException("The VTF RGBA16F pixel data is truncated.");
                float r = ReadHalf(data, source);
                float g = ReadHalf(data, source + 2);
                float b = ReadHalf(data, source + 4);
                float a = ReadHalf(data, source + 6);
                int destination = (Height - 1 - i / Width) * Width + i % Width;
                HdrPixels[destination] = new Color(SanitizeHdr(r), SanitizeHdr(g), SanitizeHdr(b), Mathf.Clamp01(SanitizeHdr(a)));
                Pixels[destination] = new Color32(ToSrgbByte(r), ToSrgbByte(g), ToSrgbByte(b), ToByte(a));
            }
        }

        private static float ReadHalf(byte[] bytes, int offset)
        {
            ushort half = U16(bytes, offset);
            int sign = (half & 0x8000) == 0 ? 1 : -1;
            int exponent = (half >> 10) & 0x1f;
            int mantissa = half & 0x03ff;
            if (exponent == 0) return sign * (mantissa == 0 ? 0f : mantissa / 1024f * 0.00006103515625f);
            if (exponent == 31) return mantissa == 0 ? sign * float.PositiveInfinity : float.NaN;
            return sign * (1f + mantissa / 1024f) * HalfExponentScales[exponent];
        }

        private static readonly float[] HalfExponentScales = BuildHalfExponentScales();

        private static float[] BuildHalfExponentScales()
        {
            float[] scales = new float[32];
            for (int i = 1; i < 31; i++) scales[i] = Mathf.Pow(2f, i - 15);
            return scales;
        }

        private static float SanitizeHdr(float value)
        {
            return float.IsNaN(value) || float.IsInfinity(value) ? 0f : Mathf.Max(0f, value);
        }

        private static byte ToSrgbByte(float linear)
        {
            linear = SanitizeHdr(linear);
            float mapped = linear / (1f + linear);
            float srgb = mapped <= 0.0031308f ? 12.92f * mapped : 1.055f * Mathf.Pow(mapped, 1f / 2.4f) - 0.055f;
            return (byte)Mathf.Clamp(Mathf.RoundToInt(srgb * 255f), 0, 255);
        }

        private static byte ToByte(float value)
        {
            return (byte)Mathf.Clamp(Mathf.RoundToInt(SanitizeHdr(value) * 255f), 0, 255);
        }

        private void DecodePixels(int offset, int bytesPerPixel, Func<int, int, Color32> readPixel)
        {
            int count = Pixels.Length;
            for (int i = 0; i < count; i++)
            {
                int source = offset + i * bytesPerPixel;
                if (source < 0 || source + bytesPerPixel > data.Length)
                    throw new InvalidDataException("The VTF pixel data is truncated.");
                int x = i % Width;
                int y = i / Width;
                Pixels[(Height - 1 - y) * Width + x] = readPixel(source, i);
            }
        }

        private void Decode5551(int offset, bool alpha)
        {
            DecodePixels(offset, 2, (p, i) =>
            {
                ushort packed = U16(data, p);
                int b = packed & 31;
                int g = (packed >> 5) & 31;
                int r = (packed >> 10) & 31;
                byte a = alpha ? (byte)((packed & 0x8000) != 0 ? 255 : 0) : (byte)255;
                return new Color32((byte)((r << 3) | (r >> 2)), (byte)((g << 3) | (g >> 2)), (byte)((b << 3) | (b >> 2)), a);
            });
        }

        private void Decode4444(int offset)
        {
            DecodePixels(offset, 2, (p, i) =>
            {
                ushort packed = U16(data, p);
                int b = packed & 15, g = (packed >> 4) & 15, r = (packed >> 8) & 15, a = packed >> 12;
                return new Color32((byte)(r * 17), (byte)(g * 17), (byte)(b * 17), (byte)(a * 17));
            });
        }

        private void DecodeDxt(int offset, bool dxt1Alpha, int kind)
        {
            int blocksWide = (Width + 3) / 4;
            int blocksHigh = (Height + 3) / 4;
            int blockBytes = kind == 1 ? 8 : 16;
            for (int by = 0; by < blocksHigh; by++)
            for (int bx = 0; bx < blocksWide; bx++)
            {
                int block = offset + (by * blocksWide + bx) * blockBytes;
                if (block < 0 || block + blockBytes > data.Length)
                    throw new InvalidDataException("The VTF DXT data is truncated.");
                Color32[] colors = DecodeColorBlock(block + (kind == 1 ? 0 : 8), dxt1Alpha && kind == 1);
                byte[] alpha = kind == 1 ? null : DecodeAlphaBlock(block, kind);
                for (int py = 0; py < 4; py++)
                for (int px = 0; px < 4; px++)
                {
                    int x = bx * 4 + px, y = by * 4 + py;
                    if (x >= Width || y >= Height) continue;
                    int pixel = py * 4 + px;
                    Color32 color = colors[pixel];
                    if (alpha != null) color.a = alpha[pixel];
                    Pixels[(Height - 1 - y) * Width + x] = color;
                }
            }
        }

        private Color32[] DecodeColorBlock(int offset, bool allowOneBitAlpha)
        {
            ushort c0 = U16(data, offset), c1 = U16(data, offset + 2);
            Color32[] palette = new Color32[4];
            palette[0] = Decode565(c0, false); palette[1] = Decode565(c1, false);
            if (c0 > c1 || !allowOneBitAlpha)
            {
                palette[2] = Mix(palette[0], palette[1], 2, 1, 3);
                palette[3] = Mix(palette[0], palette[1], 1, 2, 3);
            }
            else
            {
                palette[2] = Mix(palette[0], palette[1], 1, 1, 2);
                palette[3] = new Color32(0, 0, 0, 0);
            }
            uint indices = U32(data, offset + 4);
            Color32[] result = new Color32[16];
            for (int i = 0; i < 16; i++) result[i] = palette[(int)((indices >> (i * 2)) & 3)];
            return result;
        }

        private byte[] DecodeAlphaBlock(int offset, int kind)
        {
            byte[] result = new byte[16];
            if (kind == 2)
            {
                for (int i = 0; i < 16; i++)
                {
                    int packed = data[offset + (i >> 1)];
                    int alpha4 = (i & 1) == 0 ? packed & 15 : packed >> 4;
                    result[i] = (byte)(alpha4 * 17);
                }
                return result;
            }

            byte a0 = data[offset], a1 = data[offset + 1];
            byte[] palette = new byte[8]; palette[0] = a0; palette[1] = a1;
            if (a0 > a1)
            {
                for (int i = 1; i <= 6; i++) palette[i + 1] = (byte)(((7 - i) * a0 + i * a1) / 7);
            }
            else
            {
                for (int i = 1; i <= 4; i++) palette[i + 1] = (byte)(((5 - i) * a0 + i * a1) / 5);
                palette[6] = 0; palette[7] = 255;
            }
            ulong bits = 0;
            for (int i = 0; i < 6; i++) bits |= (ulong)data[offset + 2 + i] << (8 * i);
            for (int i = 0; i < 16; i++) result[i] = palette[(int)((bits >> (3 * i)) & 7)];
            return result;
        }

        private static int MipSize(int width, int height, int format)
        {
            if (format == 13 || format == 20) return checked(((width + 3) / 4) * ((height + 3) / 4) * 8);
            if (format == 14 || format == 15) return checked(((width + 3) / 4) * ((height + 3) / 4) * 16);
            int bytesPerPixel;
            switch (format)
            {
                case 0: case 1: case 11: case 12: case 16: bytesPerPixel = 4; break;
                case 2: case 3: bytesPerPixel = 3; break;
                case 24: bytesPerPixel = 8; break;
                case 4: case 6: case 17: case 18: case 19: case 21: case 22: bytesPerPixel = 2; break;
                case 5: case 8: bytesPerPixel = 1; break;
                default: throw new InvalidDataException("Unsupported VTF image format " + format + ".");
            }
            return checked(width * height * bytesPerPixel);
        }

        private static Color32 Decode565(ushort packed, bool swapRedBlue)
        {
            int r = (packed >> 11) & 31, g = (packed >> 5) & 63, b = packed & 31;
            byte red = (byte)((r << 3) | (r >> 2)), green = (byte)((g << 2) | (g >> 4)), blue = (byte)((b << 3) | (b >> 2));
            return new Color32(swapRedBlue ? blue : red, green, swapRedBlue ? red : blue, 255);
        }

        private static Color32 Mix(Color32 a, Color32 b, int wa, int wb, int divisor)
        {
            return new Color32((byte)((a.r * wa + b.r * wb) / divisor), (byte)((a.g * wa + b.g * wb) / divisor), (byte)((a.b * wa + b.b * wb) / divisor), 255);
        }

        private static string ReadAscii(byte[] bytes, int offset, int length) { return System.Text.Encoding.ASCII.GetString(bytes, offset, length); }
        private static ushort U16(byte[] bytes, int o) { Ensure(bytes, o, 2); return (ushort)(bytes[o] | bytes[o + 1] << 8); }
        private static uint U32(byte[] bytes, int o) { Ensure(bytes, o, 4); return (uint)(bytes[o] | bytes[o + 1] << 8 | bytes[o + 2] << 16 | bytes[o + 3] << 24); }
        private static int I32(byte[] bytes, int o) { return unchecked((int)U32(bytes, o)); }
        private static void Ensure(byte[] bytes, int o, int count) { if (o < 0 || (long)o + count > bytes.Length) throw new InvalidDataException("The VTF header or pixel data is truncated."); }
    }
}
