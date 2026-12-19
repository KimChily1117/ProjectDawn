using System;
using System.IO;
using System.IO.Compression;

// v162 (user 2026-11-12: "멀티 스레딩을 이용해서 로딩을 뒤에서 계속 하는 기능"): Texture2D.LoadImage only runs on the main thread and is what
// stalls a frame when an atlas is first drawn. This decoder has no Unity dependency, so a worker thread can turn the PNG bytes into
// the pixel rows a texture takes as raw data; the main thread is left with the upload only.
// Handles what the imported atlases are: 8-bit RGBA, not interlaced (13,911 of 13,968 files). Anything else returns null and the
// caller keeps using LoadImage.
public static class DawnPngDecoder
{
    // RGBA32, rows bottom-up (the layout Texture2D.LoadRawTextureData expects and LoadImage produces).
    public static byte[] DecodeRgba(byte[] png, out int width, out int height)
    {
        width = height = 0;

        if (png == null || png.Length < 57 || png[0] != 0x89 || png[1] != 0x50 || png[2] != 0x4E || png[3] != 0x47)
        {
            return null;
        }

        width = Be(png, 16);
        height = Be(png, 20);

        if (png[24] != 8
            || png[25] != 6
            || png[26] != 0
            || png[27] != 0
            || png[28] != 0
            || width <= 0
            || height <= 0
            || (long)width * height * 4 > int.MaxValue - 64)
        {
            return null;
        }

        int stride = width * 4;
        var pixels = new byte[stride * height];

        try
        {
            using (var idat = new IdatStream(png))
            using (var inflate = new DeflateStream(idat, CompressionMode.Decompress))
            {
                var filter = new byte[1];

                for (int y = 0; y < height; y++)
                {
                    int row = (height - 1 - y) * stride, prior = row + stride; // the PNG row above is the next row in the bottom-up buffer
                    if (!Fill(inflate, filter, 0, 1) || !Fill(inflate, pixels, row, stride))
                    {
                        return null;
                    }

                    bool first = y == 0;

                    switch (filter[0])
                    {
                        case 0:
                            break;
                        case 1:
                            for (int i = row + 4, end = row + stride; i < end; i++)
                            {
                                pixels[i] = (byte)(pixels[i] + pixels[i - 4]);
                            }

                            break;
                        case 2:
                            if (!first)
                            {
                                for (int i = 0; i < stride; i++)
                                {
                                    pixels[row + i] = (byte)(pixels[row + i] + pixels[prior + i]);
                                }
                            }

                            break;
                        case 3:
                            for (int i = 0; i < stride; i++)
                            {
                                int left = i >= 4 ? pixels[row + i - 4] : 0, up = first ? 0 : pixels[prior + i];
                                pixels[row + i] = (byte)(pixels[row + i] + ((left + up) >> 1));
                            }
                            break;
                        case 4:
                            for (int i = 0; i < stride; i++)
                            {
                                int a = i >= 4 ? pixels[row + i - 4] : 0,
                                    b = first ? 0 : pixels[prior + i],
                                    c = i >= 4 && !first
                                    ? pixels[prior + i - 4]
                                    : 0;
                                int p = a + b - c, pa = p > a ? p - a : a - p, pb = p > b ? p - b : b - p, pc = p > c ? p - c : c - p;
                                pixels[row + i] = (byte)(pixels[row + i] + (pa <= pb && pa <= pc ? a : pb <= pc ? b : c));
                            }
                            break;
                        default:
                            return null;
                    }
                }
            }
        }
        catch (InvalidDataException)
        {
            return null;
        }
        catch (IOException)
        {
            return null;
        }

        return pixels;
    }

    static int Be(byte[] b, int o) => (b[o] << 24) | (b[o + 1] << 16) | (b[o + 2] << 8) | b[o + 3];

    static bool Fill(Stream s, byte[] buffer, int offset, int count)
    {
        while (count > 0)
        {
            int n = s.Read(buffer, offset, count);

            if (n <= 0)
            {
                return false;
            }

            offset += n;
            count -= n;
        }

        return true;
    }

    // The IDAT chunks of a PNG as one stream, without the two zlib header bytes (DeflateStream wants the raw deflate data).
    sealed class IdatStream : Stream
    {
        readonly byte[] png;
        int next = 8, at, left, skip = 2;

        public IdatStream(byte[] source)
        {
            png = source;
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            int done = 0;

            while (count > 0)
            {
                if (left == 0)
                {
                    bool found = false;

                    while (next + 12 <= png.Length)
                    {
                        int length = Be(png, next);
                        bool idat = png[next + 4] == 0x49 && png[next + 5] == 0x44 && png[next + 6] == 0x41 && png[next + 7] == 0x54;
                        int data = next + 8;

                        if (length < 0 || data + length + 4 > png.Length)
                        {
                            return done;
                        }

                        next = data + length + 4;

                        if (idat && length > 0)
                        {
                            at = data;
                            left = length;
                            found = true;
                            break;
                        }
                    }

                    if (!found)
                    {
                        return done;
                    }

                    if (skip > 0)
                    {
                        int k = Math.Min(skip, left);
                        at += k;
                        left -= k;
                        skip -= k;

                        if (left == 0)
                        {
                            continue;
                        }
                    }
                }

                int n = Math.Min(count, left);
                Buffer.BlockCopy(png, at, buffer, offset, n);
                at += n;
                left -= n;
                offset += n;
                count -= n;
                done += n;
            }

            return done;
        }
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException(); set => throw new NotSupportedException();
        }

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(
            byte[] buffer,
            int offset,
            int count) => throw new NotSupportedException();
    }
}
