// SPDX-License-Identifier: GPL-2.0-or-later
// Shinji Quality Engine. Copyright (C) 2026 The Shinji developers.
using System.Buffers.Binary;
using System.Text;

namespace Shinji.Quality.Validation;

/// <summary>One top-level ISO-BMFF box (type, offset, size).</summary>
public sealed record Mp4Box(string Type, long Offset, long Size);

/// <summary>
/// Reads an MP4's top-level boxes with seeks only (mdat is never loaded). Read-only: Shinji never patches containers
/// (see TIKTOK_METHODS.md, rejected techniques); it only checks the layout FFmpeg wrote.
/// </summary>
public static class Mp4Boxes
{
    public static List<Mp4Box> TopLevel(string path)
    {
        var boxes = new List<Mp4Box>();
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        long length = fs.Length, pos = 0;
        Span<byte> header = stackalloc byte[16];
        while (pos + 8 <= length)
        {
            fs.Position = pos;
            if (fs.Read(header[..8]) < 8)
                break;
            long size = BinaryPrimitives.ReadUInt32BigEndian(header);
            string type = System.Text.Encoding.Latin1.GetString(header.Slice(4, 4));
            if (size == 1)
            {
                if (fs.Read(header.Slice(8, 8)) < 8)
                    throw new InvalidDataException($"Truncated large box '{type}' at offset {pos}.");
                size = (long)BinaryPrimitives.ReadUInt64BigEndian(header.Slice(8, 8));
            }
            else if (size == 0)
                size = length - pos; // extends to the end of the file
            if (size < 8 || pos + size > length)
                throw new InvalidDataException($"Box '{type}' at offset {pos} claims {size} bytes, beyond the file's {length}.");
            boxes.Add(new Mp4Box(type, pos, size));
            pos += size;
        }
        if (pos != length)
            throw new InvalidDataException($"{length - pos} trailing bytes after the last box.");
        return boxes;
    }

    /// <summary>The index (moov) comes before the media (mdat): players and upload pages can start before the whole file arrives.</summary>
    public static bool IsFastStart(IReadOnlyList<Mp4Box> boxes)
    {
        int moov = boxes.ToList().FindIndex(b => b.Type == "moov"), mdat = boxes.ToList().FindIndex(b => b.Type == "mdat");
        return moov >= 0 && mdat >= 0 && moov < mdat;
    }
}
