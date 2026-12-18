using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace SCADNav.Utilities
{
    /// <summary>
    /// Lightweight pure-C# PNG encoder using uncompressed DEFLATE blocks so captured camera
    /// thumbnails export to standard .png files without needing UnityEngine.ImageConversionModule.
    /// </summary>
    public static class SimplePngEncoder
    {
        static readonly uint[] CrcTable = BuildCrcTable();

        public static byte[] EncodeRgba32ToPng(Color32[] pixels, int width, int height, bool flipVertical = true)
        {
            if (pixels == null || width <= 0 || height <= 0 || pixels.Length < width * height)
                return new byte[0];

            // Raw scanlines: 1 filter byte (0) + width * 4 RGBA bytes per row (max width*4+1 <= 65535)
            int rowStride = 1 + width * 4;
            byte[] raw = new byte[height * rowStride];
            for (int y = 0; y < height; y++)
            {
                int srcY = flipVertical ? (height - 1 - y) : y;
                int dstRow = y * rowStride;
                raw[dstRow] = 0;
                int srcRow = srcY * width;
                for (int x = 0; x < width; x++)
                {
                    Color32 c = pixels[srcRow + x];
                    int p = dstRow + 1 + x * 4;
                    raw[p] = c.r;
                    raw[p + 1] = c.g;
                    raw[p + 2] = c.b;
                    raw[p + 3] = 255;
                }
            }

            byte[] zlib = BuildStoredZlib(raw);
            using (var ms = new MemoryStream())
            {
                // PNG signature
                ms.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }, 0, 8);

                // IHDR
                byte[] ihdr = new byte[13];
                WriteBE32(ihdr, 0, (uint)width);
                WriteBE32(ihdr, 4, (uint)height);
                ihdr[8] = 8;  // bit depth
                ihdr[9] = 6;  // RGBA
                ihdr[10] = 0; // compression
                ihdr[11] = 0; // filter
                ihdr[12] = 0; // interlace
                WriteChunk(ms, "IHDR", ihdr);

                // IDAT
                WriteChunk(ms, "IDAT", zlib);

                // IEND
                WriteChunk(ms, "IEND", new byte[0]);
                return ms.ToArray();
            }
        }

        static byte[] BuildStoredZlib(byte[] data)
        {
            using (var ms = new MemoryStream())
            {
                ms.WriteByte(0x78); // CMF: DEFLATE, 32K window
                ms.WriteByte(0x01); // FLG: no dict, check bits

                int offset = 0;
                int remaining = data.Length;
                while (remaining > 0 || offset == 0)
                {
                    int blockLen = Mathf.Min(remaining, 65000);
                    bool last = offset + blockLen >= data.Length;
                    ms.WriteByte((byte)(last ? 0x01 : 0x00));
                    ms.WriteByte((byte)(blockLen & 0xFF));
                    ms.WriteByte((byte)((blockLen >> 8) & 0xFF));
                    ushort nlen = (ushort)~blockLen;
                    ms.WriteByte((byte)(nlen & 0xFF));
                    ms.WriteByte((byte)((nlen >> 8) & 0xFF));
                    if (blockLen > 0) ms.Write(data, offset, blockLen);
                    offset += blockLen;
                    remaining -= blockLen;
                    if (last) break;
                }

                uint adler = Adler32(data);
                ms.WriteByte((byte)((adler >> 24) & 0xFF));
                ms.WriteByte((byte)((adler >> 16) & 0xFF));
                ms.WriteByte((byte)((adler >> 8) & 0xFF));
                ms.WriteByte((byte)(adler & 0xFF));
                return ms.ToArray();
            }
        }

        static void WriteChunk(MemoryStream ms, string type, byte[] payload)
        {
            byte[] len = new byte[4];
            WriteBE32(len, 0, (uint)payload.Length);
            ms.Write(len, 0, 4);

            byte[] headerAndData = new byte[4 + payload.Length];
            for (int i = 0; i < 4; i++) headerAndData[i] = (byte)type[i];
            if (payload.Length > 0) Buffer.BlockCopy(payload, 0, headerAndData, 4, payload.Length);
            ms.Write(headerAndData, 0, headerAndData.Length);

            uint crc = Crc32(headerAndData);
            byte[] crcBytes = new byte[4];
            WriteBE32(crcBytes, 0, crc);
            ms.Write(crcBytes, 0, 4);
        }

        static void WriteBE32(byte[] buf, int offset, uint val)
        {
            buf[offset] = (byte)((val >> 24) & 0xFF);
            buf[offset + 1] = (byte)((val >> 16) & 0xFF);
            buf[offset + 2] = (byte)((val >> 8) & 0xFF);
            buf[offset + 3] = (byte)(val & 0xFF);
        }

        static uint Adler32(byte[] data)
        {
            uint s1 = 1, s2 = 0;
            for (int i = 0; i < data.Length; i++)
            {
                s1 = (s1 + data[i]) % 65521;
                s2 = (s2 + s1) % 65521;
            }
            return (s2 << 16) | s1;
        }

        static uint[] BuildCrcTable()
        {
            var table = new uint[256];
            for (uint n = 0; n < 256; n++)
            {
                uint c = n;
                for (int k = 0; k < 8; k++)
                    c = (c & 1) != 0 ? (0xEDB88320u ^ (c >> 1)) : (c >> 1);
                table[n] = c;
            }
            return table;
        }

        static uint Crc32(byte[] bytes)
        {
            uint c = 0xFFFFFFFFu;
            for (int i = 0; i < bytes.Length; i++)
                c = CrcTable[(c ^ bytes[i]) & 0xFF] ^ (c >> 8);
            return c ^ 0xFFFFFFFFu;
        }
    }
}
